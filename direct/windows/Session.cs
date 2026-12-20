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
    public string Peer, Device;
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
    public static X509Certificate2 Issue(){
        using(var key=new RSACng(2048)){
            var req=new CertificateRequest("CN=ClearLink Direct",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection{new Oid("1.3.6.1.5.5.7.3.1")},false));
            using(var c=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-10),DateTimeOffset.UtcNow.AddHours(8))){
                var pfx=c.Export(X509ContentType.Pfx);
                try{return new X509Certificate2(pfx,(string)null,X509KeyStorageFlags.UserKeySet);}
                finally{Array.Clear(pfx,0,pfx.Length);}
            }
        }
    }
    void Attach(TcpClient socket){
        lock(gate){
            if(Closed){socket.Close();throw new ObjectDisposedException("session");}
            Socket=socket;socket.NoDelay=true;socket.ReceiveTimeout=12000;socket.SendTimeout=8000;
        }
    }
    public void Listen(IPAddress ip,IPAddress mask){
        lock(gate){
            if(Closed)throw new ObjectDisposedException("session");
            Listener=new TcpListener(ip,Port);Listener.ExclusiveAddressUse=true;Listener.Start(2);
        }
        var sock=Listener.AcceptTcpClient();
        Listener.Stop();
        Attach(sock);
        var addr=((IPEndPoint)sock.Client.RemoteEndPoint).Address;
        if(!Private(addr))throw new IOException();
        for(int i=0;i<4;i++){
            var m=mask.GetAddressBytes()[i];
            if((addr.GetAddressBytes()[i]&m)!=(ip.GetAddressBytes()[i]&m))throw new IOException();
        }
        Peer=addr.ToString();
        tls=new SslStream(sock.GetStream(),false);
        tls.AuthenticateAsServer(Certificate,false,SslProtocols.Tls12,false);
        var nonce=new byte[32];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(nonce);
        var challenge="ClearLink/1/controller/"+Fingerprint(Certificate.RawData)+"/"+Convert.ToBase64String(nonce);
        Send(challenge);
        var p=Read().Split('|');
        if(p.Length!=3||p[0]!="CL1"||p[1].Length>8192||p[2].Length>1024)throw new IOException();
        byte[] cert=Convert.FromBase64String(p[1]);
        if(X509Certificate2.GetCertContentType(cert)!=X509ContentType.Cert)throw new IOException();
        using(var remote=new X509Certificate2(cert))
        using(var rsa=remote.GetRSAPublicKey()){
            if(rsa==null || rsa.KeySize!=2048 || remote.NotBefore>DateTime.Now || remote.NotAfter<DateTime.Now ||
                !rsa.VerifyData(Encoding.ASCII.GetBytes(challenge),Convert.FromBase64String(p[2]),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))throw new AuthenticationException();
            Device=Short(Fingerprint(remote.RawData));
        }
        Socket.ReceiveTimeout=100000;
    }
    public void Dial(IPAddress ip,string pin){
        var sock=new TcpClient(AddressFamily.InterNetwork);Attach(sock);Peer=ip.ToString();
        var ar=sock.BeginConnect(ip,Port,null,null);
        if(!ar.AsyncWaitHandle.WaitOne(8000))throw new IOException();
        sock.EndConnect(ar);
        tls=new SslStream(sock.GetStream(),false,delegate(object o,X509Certificate cert,X509Chain chain,SslPolicyErrors err){
            if(cert==null)return false;
            using(var x=new X509Certificate2(cert))
                return x.NotBefore<=DateTime.Now&&x.NotAfter>=DateTime.Now&&Short(Fingerprint(x.RawData))==pin;
        });
        tls.AuthenticateAsClient("ClearLink",null,SslProtocols.Tls12,false);
        var challenge=Read();
        if(!challenge.StartsWith("ClearLink/1/controller/"+Fingerprint(tls.RemoteCertificate.GetRawCertData())+"/",StringComparison.Ordinal)||challenge.Length>160)throw new IOException();
        using(var key=Certificate.GetRSAPrivateKey()){
            var sig=key.SignData(Encoding.ASCII.GetBytes(challenge),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            Send("CL1|"+Convert.ToBase64String(Certificate.RawData)+"|"+Convert.ToBase64String(sig));
        }
        Device=Short(Fingerprint(Certificate.RawData));Socket.ReceiveTimeout=100000;
    }
    public void Send(string message){
        var data=Encoding.UTF8.GetBytes(message);
        if(data.Length<1||data.Length>65536)throw new IOException();
        var len=BitConverter.GetBytes(IPAddress.HostToNetworkOrder(data.Length));
        lock(this){
            tls.Write(len,0,4);tls.Write(data,0,data.Length);tls.Flush();
        }
    }
    byte[] Exact(int n){
        if(n<1||n>65536)throw new IOException();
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
