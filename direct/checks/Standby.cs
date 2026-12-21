using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace ClearLink {
// Compiled only in the loopback fixture. Never select a real screen or inject input.
sealed partial class Window {
    [STAThread] static void Main(){
        Session.Root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        Session.SetKey("fixture-access");
        Application.EnableVisualStyles();
        var w=new Window{Opacity=0,ShowInTaskbar=false};
        w.Shown+=async(s,e)=>{
            try{await w.Exercise();Console.WriteLine("PASS signed standby, disconnect, resume and stop");}
            catch(Exception err){Console.WriteLine(w.status.Text+" "+err);Environment.ExitCode=1;}
            finally{w.Close();}
        };
        Application.Run(w);
    }
    async Task Until(Func<bool> condition){
        for(int i=0;i<200;i++){if(condition())return;await Task.Delay(60);}
        throw new TimeoutException();
    }
    async Task Exercise(){
        Console.WriteLine("Default interface "+((Lan)lan.SelectedItem).Label);
        using(var sample=SetupImage("T",IPAddress.Parse("100.111.22.33"),"0123456789ABCDEF0123456789ABCDEF"))
        using(var shown=new System.Drawing.Bitmap(sample,236,236))
            shown.Save("setup.png",System.Drawing.Imaging.ImageFormat.Png);
        tail.Checked=true;
        if(!keep.Enabled||fast.Enabled)throw new Exception("Wrong Tailscale controls");
        foreach(Lan item in lan.Items)if(!Session.TailAddress(item.IP))throw new Exception("Unexpected fallback");
        wan.Checked=true;
        if(keep.Enabled)throw new Exception("Manual WAN should require confirmation");
        local.Checked=true;
        Console.WriteLine("PASS Tailscale selection and manual mode restrictions");
        lan.Items.Add(new Lan{IP=IPAddress.Loopback,Mask=IPAddress.Parse("255.0.0.0"),Label="fixture"});
        lan.SelectedIndex=lan.Items.Count-1;
        keep.Checked=true;start.PerformClick();
        for(int i=0;i<3;i++){
            await Until(()=>current!=null&&current.Listener!=null&&current.Socket==null);
            if(setupDeadline.HasValue)throw new Exception("Standby has a deadline");
            var host=current;
            using(var client=new Session(false)){
                client.Certificate=Session.Identity();
                client.Secret=i==0?"fixture-access":"";
                await Task.Run(()=>client.Dial(IPAddress.Loopback,Session.Short(Session.Fingerprint(host.Certificate.RawData))));
                if(i==0){
                    await Until(()=>approve.Visible);
                    approve.PerformClick();
                    await Until(()=>web!=null&&web.CoreWebView2!=null);
                    for(int n=0;n<100;n++){
                        if(await web.ExecuteScriptAsync("typeof direct!=='undefined' && direct && isHost")=="true")break;
                        await Task.Delay(100);
                    }
                    await web.ExecuteScriptAsync("let cv=document.createElement('canvas');cv.width=320;cv.height=180;cv.getContext('2d').fillRect(0,0,320,180);stream=cv.captureStream(15);source.srcObject=stream;source.play().then(()=>send('direct2'))");
                }
                await Task.Run(()=>{
                    if(client.Read()!="direct2")throw new IOException();
                    client.Send("direct2");
                    if(!client.Read().StartsWith("d:data:image/jpeg;base64,"))throw new IOException();
                });
                if(setupDeadline.HasValue)throw new Exception("Active sharing has a deadline");
                if(!active||allowed!=(i==1&&Screen.AllScreens.Length==1)||!TopMost)throw new Exception("Unexpected authorization");
                Console.WriteLine("received encrypted synthetic frame "+i);
                if(i==0&&Screen.AllScreens.Length==1){full=true;Grant(true);}
                if(i==1)Grant(false);
                if(i==2)Console.WriteLine("PASS no deadline on active sharing or trusted standby");
                if(i==2){stop.PerformClick();if(current!=null||web!=null||keep.Checked)throw new Exception();}
            }
        }
    }
}
}
