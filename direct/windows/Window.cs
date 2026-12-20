using System;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace ClearLink {
sealed class Window : Form {
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")]static extern IntPtr OpenInputDesktop(uint f,bool inherit,uint access);
    [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr d);
    [DllImport("user32.dll")]static extern bool GetUserObjectInformation(IntPtr d,int index,System.Text.StringBuilder name,int length,out int need);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")]static extern uint SendInput(uint count,Mouse[] ev,int size);
    [StructLayout(LayoutKind.Sequential)]struct Mouse {
        public uint type;public int x,y;public uint data,flags,time; public IntPtr extra;
    }
    [STAThread]static void Main(){
        SetProcessDPIAware();Application.EnableVisualStyles();Application.Run(new Window());
    }
    class Lan {
        public IPAddress IP,Mask;
        public string Label;
        public override string ToString(){return Label+"   "+IP;}
    }
    readonly PictureBox qr=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Visible=false};
    readonly Panel home=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
    readonly ComboBox lan=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly TextBox target=new TextBox(),pin=new TextBox();
    readonly Label status=new Label(),code=new Label();
    readonly Button start=new Button(),dial=new Button(),approve=new Button(),stop=new Button(),mouse=new Button();
    readonly FlowLayoutPanel bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=55,BackColor=Color.FromArgb(25,47,72)};
    readonly Timer timer=new Timer{Interval=500};
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    WebView2 web;
    Session current;
    DateTime limit,lastInput;
    Rectangle screen,normal;
    bool compact;
    bool control,hot,active,allowed,full,sessionReady,approved;
    int sequence;
    Point lastCursor;
    string pending;
    static Color ink=Color.FromArgb(20,38,63);
    static void Style(Button b,string text,int width,Color color){
        b.Text=text;b.Width=width;b.Height=38;b.ForeColor=Color.White;b.BackColor=color;b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;b.Margin=new Padding(6,8,0,0);
    }
    void Field(Control c,int x,int y,int w,int h,string value){
        c.SetBounds(x,y,w,h);c.Text=value;home.Controls.Add(c);
    }
    Window(){
        Text="清联  ·  ClearLink Direct";
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new Font("Microsoft YaHei UI",10);ForeColor=ink;BackColor=Color.FromArgb(243,247,251);
        ClientSize=new Size(820,610);MinimumSize=new Size(795,660);StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(home);Controls.Add(bar);
        Style(stop,"立即断开",112,Color.FromArgb(170,48,67));
        Style(mouse,"暂停鼠标",120,Color.FromArgb(36,95,125));
        status.Size=new Size(515,50);status.ForeColor=Color.White;status.TextAlign=ContentAlignment.MiddleLeft;
        status.Margin=new Padding(20,1,0,0);
        bar.Controls.AddRange(new Control[]{status,stop,mouse});
        Field(new Label{Font=new Font(Font.FontFamily,19,FontStyle.Bold)},30,20,750,50,"清联    /    局域网直连");
        Field(new Label(),34,78,740,30,"共享这台电脑    ·    选择与对方同一局域网的网卡，仅本次有效");
        Field(lan,34,114,470,35,"");
        Field(start,522,109,210,38,"");Style(start,"等待连接",210,Color.Teal);
        Field(qr,575,154,155,155,"");Field(code,34,165,530,90,"");code.Font=new Font("Consolas",14);
        Field(approve,34,257,480,38,"");Style(approve,"已逐组核对对方指纹，允许选择画面",460,Color.Teal);
        Field(new Label(),34,313,730,32,"连接另一台电脑    ·    输入对方显示的局域网地址与本次指纹");
        Field(target,34,351,180,34,"");Field(pin,225,351,505,34,"");
        Field(dial,34,405,210,38,"");Style(dial,"连接对方",210,ink);
        Field(new Label(),34,465,730,72,"全程可见，Ctrl + Shift + F12 急停。整屏共享后，在本机按 Ctrl + Shift + F10 单独允许或暂停鼠标。\n不提供无人值守。请勿向陌生人出示配对信息。");
        foreach(var a in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up).OrderBy(x=>x.Name)){
            foreach(var u in a.GetIPProperties().UnicastAddresses){
                if(u.Address.AddressFamily==AddressFamily.InterNetwork && Session.Private(u.Address))
                    lan.Items.Add(new Lan{IP=u.Address,Mask=u.IPv4Mask,Label=a.Name});
            }
        }
        if(lan.Items.Count>0)lan.SelectedIndex=0;
        stop.Click+=(s,e)=>Finish("已断开");mouse.Click+=(s,e)=>Grant(false);
        start.Click+=(s,e)=>Begin(true);dial.Click+=(s,e)=>Begin(false);
        approve.Click+=(s,e)=>{if(current!=null&&current.Host&&sessionReady&&!approved){approved=true;ShowPage(current);}};
        Shown+=(s,e)=>{
            hot=RegisterHotKey(Handle,1,0x4006,0x7B);
            control=RegisterHotKey(Handle,2,0x4006,0x79);
            if(!control)full=false;
            Finish(hot?"未连接 · 不使用中继":"急停快捷键被占用，请释放 Ctrl + Shift + F12 后重启");
        };
        timer.Tick+=(s,e)=>{
            if(current==null)return;
            if(DateTime.UtcNow>limit){Finish("会话超时");return;}
            if(current.Host&&(!Desktop()|| (active&&screen!=Screen.PrimaryScreen.Bounds))){Finish("屏幕状态变化，已停止");return;}
            if(active&&allowed&&(Cursor.Position!=lastCursor||Screen.AllScreens.Length!=1||WindowState==FormWindowState.Minimized))Grant(false);
        };
        timer.Start();
        SystemEvents.SessionSwitch+=Switch;
        FormClosed+=(s,e)=>{
            timer.Stop();SystemEvents.SessionSwitch-=Switch;UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);Finish("已退出");
        };
    }
    void Switch(object o,SessionSwitchEventArgs e){
        if(e.Reason!=SessionSwitchReason.SessionUnlock && !IsDisposed)BeginInvoke((Action)(()=>Finish("桌面会话变化")));
    }
    static bool Desktop(){
        var d=OpenInputDesktop(0,false,1);
        if(d==IntPtr.Zero)return false;
        try{var n=new System.Text.StringBuilder(256);int size;return GetUserObjectInformation(d,2,n,512,out size)&&n.ToString()=="Default";}
        finally{CloseDesktop(d);}
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312){
            if(m.WParam.ToInt32()==1)Finish("急停已生效");
            if(m.WParam.ToInt32()==2&&current!=null&&current.Host&&active&&full&&Screen.AllScreens.Length==1)Grant(!allowed);
            return;
        }
        base.WndProc(ref m);
    }
    void Grant(bool yes){
        allowed=yes;mouse.Visible=yes;lastCursor=Cursor.Position;
        if(web!=null&&web.CoreWebView2!=null)web.ExecuteScriptAsync("consent("+(yes?"true":"false")+")");
        if(current!=null)status.Text=current.Peer+(yes?"   已允许鼠标 · Ctrl + Shift + F12 急停":"   只读 · 已暂停鼠标");
    }
    void Input(string value){
        if(!allowed||!full||!active||current==null||!current.Host||WindowState==FormWindowState.Minimized||
            !Desktop()||Screen.AllScreens.Length!=1||screen!=Screen.PrimaryScreen.Bounds)return;
        var p=value.Split(' ');int id,kind,x,y;
        if(p.Length!=5||!int.TryParse(p[1],out id)||id<=sequence||!int.TryParse(p[2],out kind)||kind<0||kind>3||
            !int.TryParse(p[3],out x)||!int.TryParse(p[4],out y)||x<0||x>10000||y<0||y>10000)return;
        sequence=id;
        if((DateTime.UtcNow-lastInput).TotalMilliseconds<32)return;
        lastInput=DateTime.UtcNow;
        if(new[]{1,2,4,16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0))return;
        var point=new Point((screen.Width-1)*x/10000,(screen.Height-1)*y/10000);
        if(Bounds.Contains(point))return;
        if(Cursor.Position!=lastCursor){Grant(false);return;}
        var move=new Mouse{x=x*65535/10000,y=y*65535/10000,flags=0x8001};
        Mouse[] events=kind<2?new[]{move,new Mouse{flags=kind==0?2u:8u},new Mouse{flags=kind==0?4u:16u}}:
            new[]{move,new Mouse{flags=0x800,data=unchecked((uint)(kind==2?120:-120))}};
        if(SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(Mouse)))!=events.Length)Grant(false);
        lastCursor=Cursor.Position;
    }
    void Finish(string reason){
        var old=current;current=null;active=allowed=full=sessionReady=approved=false;pending=null;sequence=0;
        if(old!=null)old.Dispose();
        if(web!=null){web.Dispose();web=null;}
        TopMost=false;
        if(compact){
            compact=false;MinimumSize=new Size(795,660);Bounds=normal;
        }
        home.Visible=true;stop.Visible=mouse.Visible=approve.Visible=false;
        lan.Enabled=start.Enabled=hot&&lan.Items.Count>0;dial.Enabled=target.Enabled=pin.Enabled=true;
        qr.Visible=false;
        if(qr.Image!=null){qr.Image.Dispose();qr.Image=null;}
        code.Text="";status.Text=reason;
    }
    async void Begin(bool host){
        if(current!=null)return;
        var network=lan.SelectedItem as Lan;IPAddress ip=null;
        var key=pin.Text.Replace(" ","").Trim().ToUpperInvariant();
        if(!host&&(!IPAddress.TryParse(target.Text.Trim(),out ip)||!Session.Private(ip)||ip.ToString()!=target.Text.Trim()||key.Length!=32)){
            status.Text="请输入私网 IPv4 和 32 位指纹";return;
        }
        if(host&&(network==null||!hot))return;
        var c=new Session(host);current=c;
        lan.Enabled=start.Enabled=dial.Enabled=target.Enabled=pin.Enabled=false;stop.Visible=true;
        status.Text="正在生成临时身份…";limit=DateTime.UtcNow.AddSeconds(100);
        try{
            var cert=await Task.Run(()=>Session.Issue());
            if(c!=current){cert.Dispose();return;}
            c.Certificate=cert;
            if(host){
                code.Text=network.IP+"\n"+Session.Group(Session.Short(Session.Fingerprint(cert.RawData)));
                using(var generator=new QRCoder.QRCodeGenerator())
                using(var data=generator.CreateQrCode(network.IP+"#"+Session.Short(Session.Fingerprint(cert.RawData)),QRCoder.QRCodeGenerator.ECCLevel.M))
                using(var image=new QRCoder.QRCode(data))qr.Image=image.GetGraphic(5);
                qr.Visible=true;
                status.Text="等待连接 · TCP 47936 · 100 秒后失效";
                await Task.Run(()=>c.Listen(network.IP,network.Mask));
            }else{
                status.Text="正在核对远端证书…";
                await Task.Run(()=>c.Dial(ip,key));
            }
            if(c!=current)return;
            qr.Visible=false;sessionReady=true;
            code.Text=(host?"Peer  "+c.Peer:"Local fingerprint")+"\n"+Session.Group(c.Device);
            status.Text=host?"请逐组核对控制端指纹，陌生请求请断开":"请让对方核对下方本机指纹";
            approve.Visible=host;
            limit=DateTime.UtcNow.AddSeconds(90);
            string msg=await Task.Run(()=>c.Read());
            if(c!=current)return;
            if(!msg.StartsWith("sdp:")||(host&&!approved))throw new IOException();
            pending=msg.Substring(4);
            if(host)Receive();else{approved=true;ShowPage(c);}
            await Task.Run(()=>{c.Socket.ReceiveTimeout=15000;while(!c.Closed){if(c.Read()!="ping")throw new IOException();}});
        }catch(Exception e){if(current==c)Finish("连接结束 · "+e.GetType().Name+" · 核对地址、指纹与防火墙");}
    }
    async void ShowPage(Session c){
        try{
            home.Visible=false;status.Text=c.Peer+"   只读 · 等待画面";
            screen=Screen.PrimaryScreen.Bounds;
            web=new WebView2{Dock=DockStyle.Fill};Controls.Add(web);web.BringToFront();
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearLinkDirect","WebView"));
            if(c!=current)return;
            await web.EnsureCoreWebView2Async(env);
            if(c!=current)return;
            var core=web.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.IsStatusBarEnabled=false;
            core.NewWindowRequested+=(a,b)=>b.Handled=true;
            core.PermissionRequested+=(a,b)=>b.State=CoreWebView2PermissionState.Deny;
            core.ProcessFailed+=(a,b)=>{if(current==c)Finish("渲染进程退出");};
            core.WebMessageReceived+=(a,b)=>{
                if(c!=current||b.Source!="https://clearlink.invalid/")return;
                string msg=b.TryGetWebMessageAsString();
                if(msg=="ready"){
                    web.ExecuteScriptAsync("init("+(c.Host?"true":"false")+","+json.Serialize(c.Peer)+")");
                    if(!c.Host)Receive();
                }else if(msg=="screen"&&c.Host){full=control&&Screen.AllScreens.Length==1;}
                else if(msg=="connected"||msg=="connected-audio"){
                    active=true;limit=DateTime.UtcNow.AddHours(4);
                    status.Text=c.Peer+(full?" · 只读 · 本机 Ctrl + Shift + F10 授权鼠标":" · 只读 · 加密直连");
                    if(c.Host&&msg.Contains("audio"))TopMost=true;
                    if(c.Host&&!msg.Contains("audio")){
                        if(WindowState!=FormWindowState.Normal)WindowState=FormWindowState.Normal;
                        normal=Bounds;compact=true;TopMost=true;MinimumSize=Size.Empty;
                        WindowState=FormWindowState.Normal;
                        ClientSize=new Size(Math.Min(screen.Width,status.Width+stop.Width+mouse.Width+56),bar.Height+2);
                        Location=new Point(Math.Max(0,(screen.Width-Width)/2),0);
                    }
                }else if(msg.StartsWith("sdp:"))Transmit(c,msg);
                else if(msg.StartsWith("end:"))BeginInvoke((Action)(()=>{if(c==current)Finish(msg.Substring(4));}));
                else if(msg.StartsWith("p "))Input(msg);
            };
            Page.Open(core,env);
        }catch{if(current==c)Finish("需要可用的 Microsoft Edge WebView2 运行环境");}
    }
    void Receive(){
        if(web==null||pending==null)return;
        web.ExecuteScriptAsync("remote("+json.Serialize(pending)+")");pending=null;
    }
    async void Transmit(Session c,string msg){
        try{
            await Task.Run(()=>c.Send(msg));
            while(c==current){await Task.Delay(3500);if(c==current)await Task.Run(()=>c.Send("ping"));}
        }catch{if(c==current)Finish("连接中断");}
    }
}
}
