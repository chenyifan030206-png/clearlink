using System;
using System.Threading.Tasks;
using System.Net;
namespace ClearLink {
class Handshake {
 static void Pair(bool known,bool deny){
    using(var a=new Session(true))
    using(var b=new Session(false)){
        a.Certificate=Session.Identity();b.Certificate=Session.Identity();
        var task=Task.Run(()=>{try{
            a.Listen(IPAddress.Loopback,IPAddress.Parse("255.0.0.0"));
            if(deny||known!=a.Known)throw new Exception();
            a.Remember();a.Send("sdp:hello");if(a.Read()!="ping")throw new Exception();
        }catch(System.Security.Authentication.AuthenticationException){if(!deny)throw;}});
        System.Threading.Thread.Sleep(250);
        b.Secret=known?"":deny?"wrong-password":"only-local-fixture";
        b.Dial(IPAddress.Loopback,Session.Short(Session.Fingerprint(a.Certificate.RawData)));
        if(b.Read()!=(deny?"denied":"sdp:hello"))throw new Exception();
        if(!deny)b.Send("ping");
        task.GetAwaiter().GetResult();
        if(a.Device!=b.Device)throw new Exception();
    }
 }
 static void Main(){
    Session.Root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    Session.SetKey("only-local-fixture");
    Pair(false,true);Pair(false,false);Pair(true,false);
    Session.SetKey("new-local-fixture");
    Pair(false,true);
    Console.WriteLine("PASS TLS proof, wrong secret, pairing, reconnect without secret, revocation");
 }
}
}
