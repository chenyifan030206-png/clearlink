using System;
using System.Threading.Tasks;
using System.Net;
namespace ClearLink {
class Handshake {
 static void Main(){
    using(var a=new Session(true))
    using(var b=new Session(false)){
        a.Certificate=Session.Issue();b.Certificate=Session.Issue();
        var task=Task.Run(()=>{a.Listen(IPAddress.Loopback,IPAddress.Parse("255.0.0.0"));a.Send("sdp:hello");if(a.Read()!="ping")throw new Exception();});
        System.Threading.Thread.Sleep(200);
        b.Dial(IPAddress.Loopback,Session.Short(Session.Fingerprint(a.Certificate.RawData)));
        if(b.Read()!="sdp:hello")throw new Exception();
        b.Send("ping");task.GetAwaiter().GetResult();
        if(a.Device!=b.Device)throw new Exception();
        Console.WriteLine("PASS TLS, endpoint signature, identity, framing");
    }
 }
}
}
