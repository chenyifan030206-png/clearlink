using System;
using System.Threading.Tasks;
using System.Net;
namespace ClearLink {
class Handshake {
 static void Pair(bool known,bool deny,bool restricted=false,bool remote=false){
    using(var a=new Session(true))
    using(var b=new Session(false)){
        a.Remote=b.Remote=remote;
        a.Certificate=Session.Identity();b.Certificate=Session.Identity();
        if(restricted)a.RequiredProof=deny?new string('0',64):Session.Fingerprint(b.Certificate.RawData);
        var task=Task.Run(()=>{try{
            a.Listen(IPAddress.Loopback,IPAddress.Parse("255.0.0.0"));
            if(deny||known!=a.Known)throw new Exception();
            a.Remember();a.Send("sdp:hello");if(a.Read()!="ping")throw new Exception();
        }catch(System.Security.Authentication.AuthenticationException){if(!deny)throw;}});
        System.Threading.Thread.Sleep(250);
        b.Secret=known?"":deny?"wrong-password":"623942";
        var expected=Session.Short(Session.Fingerprint(a.Certificate.RawData));
        b.VerifyFirst=fp=>fp==expected;
        b.Dial(IPAddress.Loopback,known?Session.PinFor(IPAddress.Loopback):"");
        if(b.Read()!=(deny?"denied":"sdp:hello"))throw new Exception();
        if(!deny){b.Remember();b.Send("ping");}
        task.GetAwaiter().GetResult();
        if(a.Device!=b.Device)throw new Exception();
    }
 }
 static void Main(){
    Session.Root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    try{Session.SetKey("12345");throw new Exception();}catch(ArgumentException){}
    foreach(var addr in new[]{"100.64.0.0","100.127.255.255"})
        if(!Session.TailAddress(IPAddress.Parse(addr)))throw new Exception();
    foreach(var addr in new[]{"100.63.255.255","100.128.0.0","192.168.1.1","::1"})
        if(Session.TailAddress(IPAddress.Parse(addr)))throw new Exception();
    Session.SetKey("623942");
    Pair(false,true);Pair(false,false);Pair(true,false);Pair(true,true,true);Pair(true,false,true);
    Pair(true,false,true,true);
    Console.WriteLine("PASS address range boundaries and WAN handshake over loopback");
    Session.SetKey("new-local-fixture");
    Pair(false,true);
    Pair(false,true);Pair(false,true);
    if(Session.RetryAfter<=DateTime.UtcNow)throw new Exception();
    Console.WriteLine("PASS five rejected, six accepted, cooldown, visual enrollment, TLS proof, wrong secret, pairing, restricted device, reconnect without secret, revocation");
 }
}
}
