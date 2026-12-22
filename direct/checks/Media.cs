using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
namespace ClearLink {
class Media : Form {
    WebView2 a=new WebView2(),b=new WebView2();
    int ready=0,received=0,frames=0;
    bool direct=Environment.GetEnvironmentVariable("CL_NETWORK_TEST")=="direct";
    int typed=0;
    readonly Session server=new Session(true),client=new Session(false);
    void Connect(){
        server.Certificate=Session.Issue();client.Certificate=Session.Issue();
        var listener=System.Threading.Tasks.Task.Run(()=>server.Listen(System.Net.IPAddress.Loopback,System.Net.IPAddress.Parse("255.0.0.0")));
        System.Threading.Thread.Sleep(250);
        Session.Root=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Session.SetKey("only-local-fixture");
        client.Secret="only-local-fixture";
        client.Dial(System.Net.IPAddress.Loopback,Session.Short(Session.Fingerprint(server.Certificate.RawData)));
        listener.GetAwaiter().GetResult();
        if(server.Device!=client.Device)throw new Exception();
    }
    [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new Media());}
    public Media(){
        FormClosed+=(s,e)=>{server.Dispose();client.Dispose();};
        Width=700;Height=460;
        a.Dock=DockStyle.Left;a.Width=320;b.Dock=DockStyle.Fill;Controls.Add(b);Controls.Add(a);
        ShowInTaskbar=false;Opacity=0;
        Shown+=async(s,e)=>{
            try{
                await System.Threading.Tasks.Task.Run((Action)Connect);
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetTempPath(),"ClearLinkMediaCheck"));
                foreach(var w in new[]{a,b}){
                    await w.EnsureCoreWebView2Async(env);
                    w.CoreWebView2.WebMessageReceived+=(sender,args)=>OnMessage(w,args);
                    Page.Open(w.CoreWebView2,env);
                }
                await System.Threading.Tasks.Task.Delay(28000);Console.WriteLine("TIMEOUT");Close();
            }catch(Exception ex){Console.WriteLine(ex.GetType());Close();}
        };
    }
    async void OnMessage(WebView2 w,CoreWebView2WebMessageReceivedEventArgs args){
        var msg=args.TryGetWebMessageAsString();
        if(msg.StartsWith("d:")){
            var from=w==a?server:client;
            from.Send(msg);
            string raw=(w==a?client:server).Read();
            await (w==a?b:a).ExecuteScriptAsync("deliver("+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(raw.Substring(2))+")");
            if(msg=="d:ack"&&++frames==8)msg="frames:8";else return;
        }
        Console.WriteLine((w==a?"A ":"B ")+args.Source+" "+(msg.StartsWith("sdp:")?"sdp":msg));
        if(msg=="ready" && ++ready==2){
            string ip=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
              .Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up)
              .SelectMany(n=>n.GetIPProperties().UnicastAddresses)
              .Select(u=>u.Address).First(i=>i.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&Session.Private(i)).ToString();
            if(direct){
                await b.ExecuteScriptAsync("init(false,'127.0.0.1',true)");
                await a.ExecuteScriptAsync("init(true,'127.0.0.1',true);let cv=document.createElement('canvas');cv.width=480;cv.height=270;let ctx=cv.getContext('2d');setInterval(()=>{ctx.fillStyle='green';ctx.fillRect(Date.now()/8%400,0,20,100)},50);stream=cv.captureStream(20);source.srcObject=stream;source.play().then(beginDirect)");
                return;
            }
            await b.ExecuteScriptAsync("init(false,'"+ip+"');video.addEventListener('playing',()=>setTimeout(()=>send('frames:'+video.getVideoPlaybackQuality().totalVideoFrames),1500))");
            await a.ExecuteScriptAsync("init(true,'"+ip+"');send('capture API '+typeof navigator.mediaDevices.getDisplayMedia);let cv=document.createElement('canvas');cv.width=640;cv.height=360;let ctx=cv.getContext('2d');setInterval(()=>{ctx.fillStyle='blue';ctx.fillRect(0,0,640,360);ctx.fillStyle='red';ctx.fillRect(Date.now()/8%600,0,20,100)},40);stream=cv.captureStream(25);tx=pc.addTransceiver(stream.getVideoTracks()[0],{direction:'sendonly',sendEncodings:[{maxBitrate:1000000}]}).sender;pc.createOffer().then(local).catch(e=>send('err '+e.name+' '+e.message))");
        }else if(msg.StartsWith("sdp:")){
            var signed=await System.Threading.Tasks.Task.Run(()=>{
                var from=w==a?server:client;
                from.Send(msg);
                return (w==a?client:server).Read();
            });
            if(signed!=msg)throw new Exception();
            await (w==a?b:a).ExecuteScriptAsync("remote("+new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(signed.Substring(4))+")");
        }else if(msg.StartsWith("frames:")){
            if(int.Parse(msg.Substring(7))<1)throw new Exception();
            await b.ExecuteScriptAsync("write('p 1 0 1000 1000|bogus')");
            await System.Threading.Tasks.Task.Delay(150);
            await a.ExecuteScriptAsync("consent(true)");
            await System.Threading.Tasks.Task.Delay(400);
            await b.ExecuteScriptAsync("window.oldTicket=ticket;input(0,[5000,5000])");
            await System.Threading.Tasks.Task.Delay(250);
            await b.ExecuteScriptAsync("mode(true);$('typing').value='中文';$('submit').click()");
            await System.Threading.Tasks.Task.Delay(250);
            if(direct){
                if(await a.ExecuteScriptAsync("park() && !allow && issued.size===0 && !live")!="true")throw new Exception();
                await a.ExecuteScriptAsync("beginDirect()");
                await System.Threading.Tasks.Task.Delay(800);
                if(frames<=8||await a.ExecuteScriptAsync("live && !allow")!="true")throw new Exception();
                Console.WriteLine("PASS resume frames without automatically granting control");
            }
            await a.ExecuteScriptAsync("consent(false);consent(true)");
            await b.ExecuteScriptAsync("write('p 2 0 2000 2000|'+window.oldTicket)");
            await System.Threading.Tasks.Task.Delay(300);
            if(received!=1||typed!=1)throw new Exception();
            Console.WriteLine("PASS encrypted media and simulated input grant epoch, no OS input");
            Close();
        }else if(msg.StartsWith("t ")){
            if(msg!="t 2 5Lit5paH")throw new Exception();
            typed++;
        }else if(msg.StartsWith("p ")){
            if(msg!="p 1 0 5000 5000")throw new Exception();
            received++;
        }
    }
}
}
