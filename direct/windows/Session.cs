using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace ClearLink {
sealed class Session : IDisposable {
    public const int Port=47936;
    public TcpListener Listener;
    public TcpClient Socket;
    SslStream tls;
    public X509Certificate2 Certificate;
    public volatile bool Closed;
    public readonly bool Host;
    public string Peer, Device, Proof="", Secret="";
    public bool Remote, Known, Tcp, Tail;
    public IPAddress LocalTail;
    public static bool TailAddress(IPAddress ip){
        if(ip==null)return false;
        var b=ip.GetAddressBytes();
        return b.Length==4&&b[0]==100&&b[1]>=64&&b[1]<=127;
    }
    public Action Listening,Accepted;
    public string RequiredProof;
    public Func<string,bool> VerifyFirst;
    public static DateTime RetryAfter;
    static int failures;
    public static string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearLinkDirect","devices");
    static byte[] Load(string name){
        var path=Path.Combine(Root,name);
        return File.Exists(path)?ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser):null;
    }
    static void Store(string name,byte[] value){
        Directory.CreateDirectory(Root);
        var data=ProtectedData.Protect(value,null,DataProtectionScope.CurrentUser);
        var dst=Path.Combine(Root,name);
        string tmp=dst+Guid.NewGuid().ToString("N");
        File.WriteAllBytes(tmp,data);
        if(File.Exists(dst))File.Replace(tmp,dst,null);else File.Move(tmp,dst);
    }
    public static X509Certificate2 Identity(){
        var bytes=Load("identity");
        if(bytes==null){
            using(var c=Issue(true)){
                bytes=c.Export(X509ContentType.Pfx);Store("identity",bytes);
            }
        }
        try{return new X509Certificate2(bytes,(string)null,X509KeyStorageFlags.UserKeySet);}
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    public static bool Configured {get{return File.Exists(Path.Combine(Root,"key"));}}
    static byte[] Derive(string secret,byte[] salt){
        using(var k=new Rfc2898DeriveBytes(secret,salt,600000,HashAlgorithmName.SHA256))return k.GetBytes(32);
    }
    public static void SetKey(string secret){
        if(secret.Trim().Length<6||secret.Length>96)throw new ArgumentException();
        var salt=new byte[16];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(salt);
        var data=new byte[48];salt.CopyTo(data,0);Derive(secret,salt).CopyTo(data,16);
        Store("key",data);
    }
    static bool Match(string text){
        var data=Load("key");
        if(data==null||text.Length<6||text.Length>96)return false;
        var salt=new byte[16];Array.Copy(data,salt,16);
        var value=Derive(text,salt);int diff=0;
        for(int i=0;i<32;i++)diff|=data[i+16]^value[i];
        return diff==0;
    }
    public static void Forget(IPAddress ip){File.Delete(Path.Combine(Root,"peer-"+ip));}
    public static string PinFor(IPAddress ip){
        var pin=Load("peer-"+ip);
        return pin==null?"":Encoding.ASCII.GetString(pin);
    }
    public void Remember(){
        if(Host)Store("trust-"+Proof,Encoding.ASCII.GetBytes(Fingerprint(Load("key"))));
        else Store("peer-"+Peer,Encoding.ASCII.GetBytes(Short(Fingerprint(tls.RemoteCertificate.GetRawCertData()))));
    }
    public static bool Endpoint(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4&&b[0]>0&&b[0]<224&&b[0]!=127&&!(b[0]==169&&b[1]==254);
    }
    readonly object gate=new object();
    public Session(bool host){Host=host;}
    public static bool Private(IPAddress ip){
        var b=ip.GetAddressBytes();
        return b.Length==4 && (b[0]==10 || (b[0]==192&&b[1]==168) || (b[0]==172&&b[1]>=16&&b[1]<=31));
    }
    public static string Fingerprint(byte[] der){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(der)).Replace("-","");
    }
    public static string Short(string fp){return fp.Substring(0,32);}
    public static string Group(string fp){
        string text="";
        for(int i=0;i<fp.Length;i+=4)text+=(i==0?"":" ")+fp.Substring(i,Math.Min(4,fp.Length-i));
        return text;
    }
    public static X509Certificate2 Issue(bool persist=false){
        using(var key=new RSACng(2048)){
            var req=new CertificateRequest("CN=ClearLink Direct",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
            using(var c=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-10),DateTimeOffset.UtcNow.AddYears(3))){
                var pfx=c.Export(X509ContentType.Pfx);
                try{return new X509Certificate2(pfx,(string)null,persist?X509KeyStorageFlags.Exportable:X509KeyStorageFlags.UserKeySet);}
                finally{Array.Clear(pfx,0,pfx.Length);}
            }
        }
    }
    void Attach(TcpClient socket){
        lock(gate){
            if(Closed){socket.Close();throw new ObjectDisposedException("session");}
            Socket=socket;socket.NoDelay=true;socket.ReceiveTimeout=85000;socket.SendTimeout=8000;
        }
    }
    public void Listen(IPAddress ip,IPAddress mask){
        if(DateTime.UtcNow<RetryAfter)throw new AuthenticationException();
        lock(gate){
            if(Closed)throw new ObjectDisposedException("session");
            Listener=new TcpListener(ip,Port);Listener.ExclusiveAddressUse=true;Listener.Start(2);
        }
        if(Listening!=null)Listening();
        var sock=Listener.AcceptTcpClient();
        Listener.Stop();
        Attach(sock);
        var addr=((IPEndPoint)sock.Client.RemoteEndPoint).Address;
        if(Tail&&(!Remote||!TailAddress(ip)||!TailAddress(addr)))throw new IOException();
        if(!Remote&&!Private(addr))throw new IOException();
        for(int i=0;!Remote&&i<4;i++){
            var m=mask.GetAddressBytes()[i];
            if((addr.GetAddressBytes()[i]&m)!=(ip.GetAddressBytes()[i]&m))throw new IOException();
        }
        Peer=addr.ToString();
        if(Accepted!=null)Accepted();
        tls=new SslStream(sock.GetStream(),false);
        tls.AuthenticateAsServer(Certificate,false,SslProtocols.Tls12,false);
        var nonce=new byte[32];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(nonce);
        Socket.ReceiveTimeout=85000;
        var challenge="ClearLink/2/controller/"+Fingerprint(Certificate.RawData)+"/"+Convert.ToBase64String(nonce);
        Send(challenge);
        var p=Read().Split('|');
        if(p.Length!=5||p[0]!="CL2"||p[3].Length>512||(p[4]!="wan"&&p[4]!="lan")||Remote!=(p[4]=="wan")||p[1].Length>8192||p[2].Length>1024)throw new IOException();
        byte[] cert=Convert.FromBase64String(p[1]);
        if(X509Certificate2.GetCertContentType(cert)!=X509ContentType.Cert)throw new IOException();
        using(var remote=new X509Certificate2(cert))
        using(var rsa=remote.GetRSAPublicKey()){
            if(rsa==null || rsa.KeySize!=2048 || remote.NotBefore>DateTime.Now || remote.NotAfter<DateTime.Now ||
                !rsa.VerifyData(Encoding.ASCII.GetBytes(challenge),Convert.FromBase64String(p[2]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new AuthenticationException();
            Proof=Fingerprint(remote.RawData);
            Device=Short(Proof);
            var stored=Load("trust-"+Proof);
            Known=stored!=null&&Configured&&Encoding.ASCII.GetString(stored)==Fingerprint(Load("key"));
            if(RequiredProof!=null&&(!Known||Proof!=RequiredProof)){
                Send("denied");throw new AuthenticationException();
            }
            if(!Known&&!Match(Encoding.UTF8.GetString(Convert.FromBase64String(p[3])))){
                if(++failures>=3){RetryAfter=DateTime.UtcNow.AddSeconds(30);failures=0;}
                Send("denied");throw new AuthenticationException();
            }
            failures=0;
            Tcp=Remote||Tcp;
        }
        Socket.ReceiveTimeout=100000;
    }
    public void Dial(IPAddress ip,string pin){
        var sock=new TcpClient(AddressFamily.InterNetwork);Attach(sock);Peer=ip.ToString();
        if(Tail){
            if(!Remote||!TailAddress(ip)||!TailAddress(LocalTail))throw new IOException();
            sock.Client.Bind(new IPEndPoint(LocalTail,0));
        }
        var ar=sock.BeginConnect(ip,Port,null,null);
        if(!ar.AsyncWaitHandle.WaitOne(8000))throw new IOException();
        sock.EndConnect(ar);
        tls=new SslStream(sock.GetStream(),false,delegate(object o,X509Certificate cert,X509Chain chain,SslPolicyErrors err){
            if(cert==null)return false;
            using(var x=new X509Certificate2(cert)){
                if(x.NotBefore>DateTime.Now||x.NotAfter<DateTime.Now)return false;
                var found=Short(Fingerprint(x.RawData));
                if(pin.Length==0&&VerifyFirst!=null&&VerifyFirst(found))pin=found;
                return found==pin;
            }
        });
        tls.AuthenticateAsClient("ClearLink",null,SslProtocols.Tls12,false);
        if(pin.Length!=32||Short(Fingerprint(tls.RemoteCertificate.GetRawCertData()))!=pin)throw new AuthenticationException();
        var challenge=Read();
        if(!challenge.StartsWith("ClearLink/2/controller/"+Fingerprint(tls.RemoteCertificate.GetRawCertData())+"/",StringComparison.Ordinal)||challenge.Length>160)throw new IOException();
        using(var key=Certificate.GetRSAPrivateKey()){
            var sig=key.SignData(Encoding.ASCII.GetBytes(challenge),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            Send("CL2|"+Convert.ToBase64String(Certificate.RawData)+"|"+Convert.ToBase64String(sig)+"|"+Convert.ToBase64String(Encoding.UTF8.GetBytes(Secret))+"|"+(Remote?"wan":"lan"));
            Secret="";
        }
        Device=Short(Fingerprint(Certificate.RawData));Socket.ReceiveTimeout=100000;
    }
    public void Send(string message){
        var data=Encoding.UTF8.GetBytes(message);
        if(data.Length<1||data.Length>2097152)throw new IOException();
        var len=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(data.Length));
        lock(this){
            tls.Write(len,0,4);tls.Write(data,0,data.Length);tls.Flush();
        }
    }
    byte[] Exact(int n){
        if(n<1||n>(Host?65536:2097152))throw new IOException();
        byte[] b=new byte[n];
        for(int p=0;p<n;){int r=tls.Read(b,p,n-p);if(r==0)throw new EndOfStreamException();p+=r;}
        return b;
    }
    public string Read(){
        return new UTF8Encoding(false,true).GetString(Exact(IPAddress.NetworkToHostOrder(BitConverter.ToInt32(Exact(4),0))));
    }
    public void Dispose(){
        lock(gate){
            if(Closed)return;
            Closed=true;
            if(Listener!=null)Listener.Stop();
            if(Socket!=null)Socket.Close();
            if(Certificate!=null)Certificate.Dispose();
        }
    }
}
}
