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
    readonly CheckBox wan=new CheckBox{AutoSize=true};
    readonly TextBox localKey=new TextBox{UseSystemPasswordChar=true,MaxLength=96},access=new TextBox{UseSystemPasswordChar=true,MaxLength=96};
    readonly Button save=new Button();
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
        Style(mouse,"暂停操作",120,Color.FromArgb(36,95,125));
        status.Size=new Size(515,50);status.ForeColor=Color.White;status.TextAlign=ContentAlignment.MiddleLeft;
        status.Margin=new Padding(20,1,0,0);
        bar.Controls.AddRange(new Control[]{status,stop,mouse});
        Field(new Label{Font=new Font(Font.FontFamily,18,FontStyle.Bold)},28,14,400,42,"清联   /   设备连接");
        Field(wan,435,23,350,30,"异地直连   ·   已有路由或手动公网 IPv4");
        Field(new Label(),30,69,710,26,"共享本机     选择网卡，首次设置 12–96 位访问密钥");
        Field(lan,30,100,455,32,"");
        Field(start,505,94,241,38,"");Style(start,"等待连接",241,Color.Teal);
        Field(localKey,30,148,300,32,"");
        Field(save,343,142,220,38,"");Style(save,Session.Configured?"改密并撤销全部信任":"设置访问密钥",220,ink);
        Field(qr,596,135,153,153,"");Field(code,30,186,555,66,"");code.Font=new Font("Consolas",13);
        Field(approve,30,253,510,38,"");Style(approve,"已核对指纹 · 信任此设备并选择画面",510,Color.Teal);
        Field(new Label(),30,307,720,27,"连接设备     目标 IPv4                       首次填写对方指纹，已配对可留空");
        Field(target,30,339,191,34,"");Field(pin,234,339,510,34,"");
        Field(new Label(),30,379,720,26,"首次输入访问密钥  ·  后续由设备签名验证");
        Field(access,30,414,455,34,"");
        Field(dial,505,407,240,38,"");Style(dial,"连接设备",240,ink);
        Field(new Label(),30,468,745,74,"整屏共享后，点「允许操作」启用鼠标和文字。Ctrl + Shift + F12 急停。\n异地仅限已有可达路径。不会替你开放端口。");
        save.Click+=(s,e)=>{
            if(current!=null)return;
            if(Session.Configured&&MessageBox.Show("确认重设密钥并撤销所有已配对控制端？","清联",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{Session.SetKey(localKey.Text);localKey.Clear();save.Text="改密并撤销全部信任";status.Text="密钥已保存 · 已清除旧授权";}
            catch{status.Text="密钥保存失败，请输入至少 12 位";}
        };
        foreach(var a in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up).OrderBy(x=>x.Name)){
            foreach(var u in a.GetIPProperties().UnicastAddresses){
                if(u.Address.AddressFamily==AddressFamily.InterNetwork && Session.Endpoint(u.Address))
                    lan.Items.Add(new Lan{IP=u.Address,Mask=u.IPv4Mask,Label=a.Name});
            }
        }
        if(lan.Items.Count>0)lan.SelectedIndex=0;
        foreach(Lan item in lan.Items)if(Session.Private(item.IP)){lan.SelectedItem=item;break;}
        stop.Click+=(s,e)=>Finish("已断开");mouse.Click+=(s,e)=>{if(full&&active)Grant(!allowed);};
        start.Click+=(s,e)=>Begin(true);dial.Click+=(s,e)=>Begin(false);
        approve.Click+=(s,e)=>{if(current!=null&&current.Host&&sessionReady&&!approved){try{current.Remember();approved=true;ShowPage(current);}catch{Finish("无法保存设备身份");}}};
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
            if(active&&allowed&&(Moved()||Screen.AllScreens.Length!=1||WindowState==FormWindowState.Minimized))Grant(false);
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
        allowed=yes;mouse.Visible=full;mouse.Text=yes?"暂停操作":"允许操作";lastCursor=Cursor.Position;
        if(web!=null&&web.CoreWebView2!=null)web.ExecuteScriptAsync("consent("+(yes?"true":"false")+")");
        if(current!=null)status.Text=current.Peer+(yes?"   已允许鼠标及文字 · Ctrl + Shift + F12 急停":"   只读 · 已暂停操作");
    }
    bool Moved(){return Math.Abs(Cursor.Position.X-lastCursor.X)>3||Math.Abs(Cursor.Position.Y-lastCursor.Y)>3;}
    [StructLayout(LayoutKind.Explicit,Size=40)]struct KeyEvent {
        [FieldOffset(0)] public uint type;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
    }
    [DllImport("user32.dll",EntryPoint="SendInput")]static extern uint SendText(uint count,KeyEvent[] ev,int size);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    void Input(string value){
        if(!allowed||!full||!active||current==null||!current.Host||WindowState==FormWindowState.Minimized||
            !Desktop()||Screen.AllScreens.Length!=1||screen!=Screen.PrimaryScreen.Bounds)return;
        var p=value.Split(' ');int id,kind,x,y;
        if(p.Length==3&&p[0]=="t"&&int.TryParse(p[1],out id)&&id>sequence){
            if(GetForegroundWindow()==Handle||Moved()||p[2].Length>684)return;
            if(new[]{16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0))return;
            string valueText;
            try{valueText=new System.Text.UTF8Encoding(false,true).GetString(Convert.FromBase64String(p[2]));}
            catch(FormatException){return;}catch(System.Text.DecoderFallbackException){return;}
            if(valueText.Length<1||valueText.Length>128||valueText.Any(char.IsControl))return;
            sequence=id;
            var keys=valueText.SelectMany(ch=>new[]{new KeyEvent{type=1,scan=ch,flags=4},new KeyEvent{type=1,scan=ch,flags=6}}).ToArray();
            if(SendText((uint)keys.Length,keys,40)!=keys.Length)Grant(false);
            return;
        }
        if(p.Length!=5||!int.TryParse(p[1],out id)||id<=sequence||!int.TryParse(p[2],out kind)||kind<0||kind>5||
            !int.TryParse(p[3],out x)||!int.TryParse(p[4],out y)||x<0||x>10000||y<0||y>10000)return;
        sequence=id;
        if(kind==4&&(DateTime.UtcNow-lastInput).TotalMilliseconds<30)return;
        lastInput=DateTime.UtcNow;
        if(new[]{1,2,4,16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0))return;
        var point=new Point((screen.Width-1)*x/10000,(screen.Height-1)*y/10000);
        if(Bounds.Contains(point))return;
        if(Moved()){Grant(false);return;}
        var move=new Mouse{x=x*65535/10000,y=y*65535/10000,flags=0x8001};
        Mouse[] events=kind==4?new[]{move}:kind==5?new[]{move,new Mouse{flags=32},new Mouse{flags=64}}:kind<2?new[]{move,new Mouse{flags=kind==0?2u:8u},new Mouse{flags=kind==0?4u:16u}}:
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
        localKey.Enabled=save.Enabled=access.Enabled=wan.Enabled=true;access.Clear();
        lan.Enabled=start.Enabled=hot&&lan.Items.Count>0;dial.Enabled=target.Enabled=pin.Enabled=true;
        qr.Visible=false;
        if(qr.Image!=null){qr.Image.Dispose();qr.Image=null;}
        code.Text="";status.Text=reason;
    }
    async void Begin(bool host){
        if(current!=null)return;
        var network=lan.SelectedItem as Lan;IPAddress ip=null;
        var key=pin.Text.Replace(" ","").Trim().ToUpperInvariant();
        if(!host&&IPAddress.TryParse(target.Text.Trim(),out ip)&&key.Length==0&&Session.Endpoint(ip))key=Session.PinFor(ip);
        if(host&&!Session.Configured){status.Text="请先设置访问密钥";return;}
        if(!host&&(ip==null&&!IPAddress.TryParse(target.Text.Trim(),out ip)||!Session.Endpoint(ip)||(!wan.Checked&&!Session.Private(ip))||ip.ToString()!=target.Text.Trim()||key.Length!=32)){
            status.Text="检查地址与连接模式，首次连接需 32 位指纹";return;
        }
        if(host&&(network==null||!hot))return;
        if(host&&!wan.Checked&&!Session.Private(network.IP)){status.Text="局域网模式请选择私网网卡";return;}
        var c=new Session(host){Remote=wan.Checked,Secret=host?"":access.Text};current=c;
        localKey.Enabled=save.Enabled=access.Enabled=wan.Enabled=false;
        lan.Enabled=start.Enabled=dial.Enabled=target.Enabled=pin.Enabled=false;stop.Visible=true;
        status.Text="正在读取本机身份…";limit=DateTime.UtcNow.AddSeconds(100);
        try{
            var cert=await Task.Run(()=>Session.Identity());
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
            status.Text=host?(c.Known?"已配对 · 请确认本次共享":"请核对指纹后信任，陌生请求请断开"):"请让对方核对下方本机指纹";
            approve.Text=c.Known?"已配对 · 允许本次共享":"已核对指纹 · 信任此设备并选择画面";approve.Visible=host;
            limit=DateTime.UtcNow.AddSeconds(90);
            string msg=await Task.Run(()=>c.Read());
            if(c!=current)return;
            if(msg=="denied"){Finish("访问密钥不正确或已撤销，请重新输入");return;}
            if(c.Remote&&msg=="direct2"&&(!host||approved)){}
            else if(c.Remote||!msg.StartsWith("sdp:")||(host&&!approved))throw new IOException();
            pending=c.Remote?null:msg.Substring(4);
            if(host){if(c.Remote)await web.ExecuteScriptAsync("beginDirect()");else Receive();}else{c.Remember();approved=true;ShowPage(c);}
            await Task.Run(()=>{c.Socket.ReceiveTimeout=15000;while(!c.Closed){string line=c.Read();if(line=="ping")continue;
                if(!c.Remote||!line.StartsWith("d:")||line.Length>(c.Host?1500:2097152))throw new IOException();
                Invoke((Action)(()=>{if(c==current&&web!=null)web.ExecuteScriptAsync("deliver("+json.Serialize(line.Substring(2))+")");}));}});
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
                    web.ExecuteScriptAsync("init("+(c.Host?"true":"false")+","+json.Serialize(c.Peer)+","+(c.Remote?"true":"false")+")");
                    if(!c.Host){Receive();if(c.Remote)Transmit(c,"direct2");}
                }else if(msg=="screen"&&c.Host){full=Screen.AllScreens.Length==1;}
                else if(msg=="connected"||msg=="connected-audio"){
                    active=true;if(full){mouse.Visible=true;mouse.Text="允许操作";}limit=DateTime.UtcNow.AddHours(4);
                    status.Text=c.Peer+(full?" · 只读 · 允许操作将开放鼠标与文字":" · 只读 · 加密直连");
                    if(c.Host&&msg.Contains("audio"))TopMost=true;
                    if(c.Host&&!msg.Contains("audio")){
                        if(WindowState!=FormWindowState.Normal)WindowState=FormWindowState.Normal;
                        normal=Bounds;compact=true;TopMost=true;MinimumSize=Size.Empty;
                        WindowState=FormWindowState.Normal;
                        ClientSize=new Size(Math.Min(screen.Width,status.Width+stop.Width+mouse.Width+56),bar.Height+2);
                        Location=new Point(Math.Max(0,(screen.Width-Width)/2),0);
                    }
                }else if(msg.StartsWith("d:")&&c.Remote){Forward(c,msg);}
                else if(msg=="direct2"||msg.StartsWith("sdp:"))Transmit(c,msg);
                else if(msg.StartsWith("end:"))BeginInvoke((Action)(()=>{if(c==current)Finish(msg.Substring(4));}));
                else if(msg.StartsWith("p ")||msg.StartsWith("t "))Input(msg);
            };
            Page.Open(core,env);
        }catch{if(current==c)Finish("需要可用的 Microsoft Edge WebView2 运行环境");}
    }
    async void Forward(Session c,string msg){
        try{await Task.Run(()=>c.Send(msg));}catch{if(current==c)Finish("直连中断");}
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
