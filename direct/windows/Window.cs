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
    readonly PictureBox scan=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Visible=false};
    readonly Button quick=new Button();
    readonly PictureBox qr=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Visible=false};
    readonly Panel home=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
    readonly ComboBox lan=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly CheckBox keep=new CheckBox{AutoSize=true},fast=new CheckBox{AutoSize=true};
    bool standby,resumeInput;
    string trusted;
    readonly RadioButton local=new RadioButton{AutoSize=true,Checked=true},tail=new RadioButton{AutoSize=true},wan=new RadioButton{AutoSize=true};
    bool RemoteMode {get{return tail.Checked||wan.Checked;}}
    readonly TextBox localKey=new TextBox{UseSystemPasswordChar=true,MaxLength=96},access=new TextBox{UseSystemPasswordChar=true,MaxLength=96};
    readonly Button save=new Button();
    readonly TextBox target=new TextBox();
    readonly Label status=new Label(),code=new Label();
    readonly Button start=new Button(),dial=new Button(),approve=new Button(),stop=new Button(),mouse=new Button();
    readonly FlowLayoutPanel bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=55,WrapContents=false,BackColor=Color.FromArgb(25,47,72)};
    readonly Timer timer=new Timer{Interval=500};
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    WebView2 web;
    Session current;
    DateTime lastInput;
    DateTime? setupDeadline;
    Rectangle screen,normal;
    Size normalMinimum;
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
    static readonly Color jade=Color.FromArgb(0,111,99);
    readonly Label address=new Label(),detail=new Label();
    readonly Button forget=new Button();
    static Bitmap SetupImage(string mode,IPAddress ip,string pin){
        var payload="CL15|"+mode+"|"+ip+"|"+pin;
        using(var generator=new QRCoder.QRCodeGenerator())
        using(var data=generator.CreateQrCode(payload,QRCoder.QRCodeGenerator.ECCLevel.M))
        using(var image=new QRCoder.QRCode(data))return image.GetGraphic(7);
    }
    static Bitmap Pattern(string fp){
        var colors=new[]{ink,jade,Color.FromArgb(236,154,58),Color.FromArgb(204,224,233)};
        var img=new Bitmap(144,144);
        using(var g=Graphics.FromImage(img)){
            g.Clear(Color.White);
            for(int i=0;i<64;i++){
                int n=Convert.ToInt32(fp[i/2].ToString(),16);
                using(var brush=new SolidBrush(colors[(i%2==0?n>>2:n)&3]))
                    g.FillRectangle(brush,(i%8)*18,(i/8)*18,16,16);
            }
        }
        return img;
    }
    bool Verify(Session c,string fp){
        return (bool)Invoke((Func<bool>)(()=>{
            if(current!=c)return false;
            using(var dialog=new Form{Text="首次连接",ClientSize=new Size(390,335),Font=Font,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false,BackColor=Color.White})
            using(var image=Pattern(fp)){
                dialog.Controls.Add(new PictureBox{Image=image,Bounds=new Rectangle(123,78,144,144)});
                dialog.Controls.Add(new Label{Text="请核对共享电脑上的设备图案\n图案一致才可发送访问密钥",TextAlign=ContentAlignment.MiddleCenter,Bounds=new Rectangle(10,10,370,55)});
                var yes=new Button{DialogResult=DialogResult.OK,Location=new Point(190,262)};
                var no=new Button{DialogResult=DialogResult.Cancel,Location=new Point(34,262)};
                Style(yes,"一致，继续",164,jade);Style(no,"取消",140,ink);
                dialog.Controls.AddRange(new Control[]{yes,no});dialog.CancelButton=no;
                using(var timeout=new Timer{Interval=500}){
                    timeout.Tick+=(sender,e)=>{if(current!=c)dialog.Close();};timeout.Start();
                    return dialog.ShowDialog(this)==DialogResult.OK&&current==c;
                }
            }
        }));
    }
    static void Put(Control parent,Control item,int x,int y,int w,int h,string title){
        item.SetBounds(x,y,w,h);item.Text=title;parent.Controls.Add(item);
    }
    void Hint(Control parent,int y,string text){
        Put(parent,new Label{ForeColor=Color.FromArgb(71,93,111)},24,y,266,24,text);
    }
    void Field(Panel panel,TextBox box,int y){
        var border=new Panel{BackColor=Color.FromArgb(228,237,242)};
        Put(panel,border,24,y,340,42,"");
        box.BorderStyle=BorderStyle.None;box.BackColor=border.BackColor;box.ForeColor=ink;
        Put(border,box,12,10,316,25,"");
    }
    void Pairing(bool show){
        foreach(Control item in code.Parent.Controls)
            item.Visible=item==scan||item==qr||item==approve||item==code?false:!show;
        code.Visible=show;
    }
    Window(){
        Text="清联  ·  ClearLink Direct";
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new Font("Microsoft YaHei UI",10);ForeColor=ink;BackColor=Color.FromArgb(243,247,251);
        ClientSize=new Size(880,646);MinimumSize=new Size(890,680);StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(home);Controls.Add(bar);
        Style(stop,"立即断开",112,Color.FromArgb(170,48,67));
        Style(mouse,"暂停操作",120,Color.FromArgb(36,95,125));
        status.AutoEllipsis=true;status.Size=new Size(515,50);status.ForeColor=Color.White;status.TextAlign=ContentAlignment.MiddleLeft;
        status.Margin=new Padding(20,1,0,0);
        bar.Controls.AddRange(new Control[]{status,stop,mouse});
        bar.SizeChanged+=(s,e)=>FitBar();
        stop.VisibleChanged+=(s,e)=>FitBar();
        mouse.VisibleChanged+=(s,e)=>FitBar();
        var brand=new Panel{BackColor=jade};
        brand.Paint+=(s,e)=>{
            var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.ScaleTransform(brand.Width/44f,brand.Height/44f);
            using(var pen=new Pen(Color.White,3)){
                g.DrawRectangle(pen,8,10,20,15);g.DrawRectangle(pen,16,19,20,15);
            }
        };
        Put(home,brand,34,16,44,44,"");
        Put(home,new Label{Font=new Font(Font.FontFamily,18,FontStyle.Bold)},91,19,305,42,"清联   ClearLink");
        Put(home,local,420,27,90,30,"局域网");
        Put(home,tail,523,27,185,30,"异地 · Tailscale");
        Put(home,wan,704,27,138,30,"手动 IPv4");
        var left=new Panel{BackColor=Color.White};
        var right=new Panel{BackColor=Color.White};
        Put(home,left,34,77,390,460,"");
        Put(home,right,448,77,390,460,"");
        var title=new Font(Font.FontFamily,15,FontStyle.Bold);
        Put(left,new Label{Font=title,ForeColor=jade},24,20,320,38,"共享这台电脑");
        Put(right,new Label{Font=title},24,20,320,38,"连接另一台电脑");
        Put(left,address,24,65,340,37,"");address.Font=new Font("Consolas",17,FontStyle.Bold);
        Put(left,lan,24,109,340,32,"");
        Hint(left,161,"本机访问密钥    ·    至少 6 位");
        Field(left,localKey,188);
        Put(left,save,24,241,340,38,"");Style(save,Session.Configured?"更换密钥并撤销信任":"保存访问密钥",340,ink);
        Put(left,keep,24,291,340,28,"保持被控 · 允许原设备重连");
        Put(left,fast,24,321,340,28,"高速画面与声音 · WebRTC");
        keep.CheckedChanged+=(o,e)=>{if(keep.Checked)fast.Checked=false;fast.Enabled=!RemoteMode&&!keep.Checked;};

        Put(left,start,24,358,157,38,"");Style(start,"等待连接",157,ink);
        Put(left,quick,190,358,174,38,"");Style(quick,"一键异地共享",174,jade);
        quick.Click+=(o,e)=>{
            if(current!=null||!hot)return;
            if(!Session.Configured){status.Text="请先设置并保存访问密钥";localKey.Focus();return;}
            bool requested=keep.Checked;
            tail.Checked=true;keep.Checked=requested;Begin(true);
        };
        Put(left,detail,24,405,340,50,"");
        detail.ForeColor=jade;
        Hint(right,70,"电脑地址");
        Field(right,target,100);
        Hint(right,161,"访问密钥    ·    已配对可留空");
        Field(right,access,188);
        Put(right,dial,24,241,340,38,"");Style(dial,"连接电脑",340,jade);
        Put(right,forget,24,295,340,38,"");Style(forget,"忘记此地址",340,Color.FromArgb(235,243,247));forget.ForeColor=ink;
        foreach(var pair in new[]{Tuple.Create(left,localKey),Tuple.Create(right,access)}){
            var field=pair.Item2;
            var eye=new CheckBox{AutoSize=true,ForeColor=jade};
            Put(pair.Item1,eye,302,160,62,24,"显示");
            eye.BringToFront();
            eye.CheckedChanged+=(o,e)=>field.UseSystemPasswordChar=!eye.Checked;
            field.TextChanged+=(o,e)=>{if(field.TextLength==0)eye.Checked=false;};
        }
        Put(right,new Label{ForeColor=Color.SlateGray},24,355,340,80,"手机扫码可自动填写地址和连接方式。\n请勿向陌生人提供访问密钥。");
        Put(right,code,16,12,358,72,"");code.TextAlign=ContentAlignment.MiddleCenter;code.BackColor=Color.White;
        Put(right,scan,77,84,236,236,"");
        Put(right,qr,139,327,112,112,"");
        Put(right,approve,24,312,340,38,"");Style(approve,"确认共享",340,jade);
        Put(home,new Label{ForeColor=Color.SlateGray},35,554,825,32,"共享无时长上限  ·  仅原授权设备可重连  ·  Ctrl + Shift + F12 急停  ·  锁屏即停止");
        lan.SelectedIndexChanged+=(s,e)=>{
            var net=lan.SelectedItem as Lan;
            if(net!=null)address.Text=net.IP.ToString();
        };
        forget.Click+=(s,e)=>{
            IPAddress ip;
            if(!IPAddress.TryParse(target.Text.Trim(),out ip)||!Session.Endpoint(ip)){status.Text="请输入要忘记的电脑地址";return;}
            if(MessageBox.Show("忘记设备后，下次将重新核对图案。确定继续？","清联",MessageBoxButtons.YesNo)==DialogResult.Yes){
                try{Session.Forget(ip);status.Text="已忘记设备";}catch{status.Text="无法移除设备记录";}
            }
        };
        save.Click+=(s,e)=>{
            if(current!=null)return;
            if(Session.Configured&&MessageBox.Show("确认重设密钥并撤销所有已配对控制端？","清联",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            try{Session.SetKey(localKey.Text);localKey.Clear();detail.Text="密钥已设置";save.Text="更换密钥并撤销信任";status.Text="密钥已保存 · 已清除旧授权";}
            catch{status.Text="密钥保存失败，请输入至少 6 位";}
        };
        foreach(var mode in new[]{local,tail,wan})mode.CheckedChanged+=(o,e)=>{
            if(!((RadioButton)o).Checked||current!=null)return;
            keep.Checked=fast.Checked=false;
            keep.Enabled=!wan.Checked;fast.Enabled=!RemoteMode;
            Networks();
            status.Text=tail.Checked?"异地共享 · 两端需登录同一个 Tailscale 网络":"请选择电脑地址";
        };
        Networks();
        stop.Click+=(s,e)=>Finish("已断开");mouse.Click+=(s,e)=>{if(full&&active)Grant(!allowed);};
        start.Click+=(s,e)=>Begin(true);dial.Click+=(s,e)=>Begin(false);
        approve.Click+=(s,e)=>{if(current!=null&&current.Host&&sessionReady&&!approved){try{current.Remember();approved=true;ShowPage(current);}catch{Finish("无法保存设备身份");}}};
        Shown+=(s,e)=>{
            hot=RegisterHotKey(Handle,1,0x4006,0x7B);
            control=RegisterHotKey(Handle,2,0x4006,0x79);
            if(!control)full=false;
            ActiveControl=target;Finish(hot?"就绪     /     未连接":"急停快捷键被占用，请释放 Ctrl + Shift + F12 后重启");
        };
        timer.Tick+=(s,e)=>{
            if(current==null)return;
            if(setupDeadline.HasValue&&DateTime.UtcNow>=setupDeadline.Value){Finish("等待连接或确认超时");return;}
            if(current.Host&&(!Desktop()|| (active&&screen!=Screen.PrimaryScreen.Bounds))){Finish("屏幕状态变化，已停止");return;}
            if(current.Tail&&current.Host&&!TailConnected()){
                Finish("Tailscale 已断开，请重新连接后再共享");return;
            }
            if(standby&&trusted!=null&&(screen!=Screen.PrimaryScreen.Bounds||WindowState==FormWindowState.Minimized)){Finish("共享状态已变更");return;}
            if(resumeInput&&(Moved()||Screen.AllScreens.Length!=1))resumeInput=false;
            if(active&&allowed&&(Moved()||Screen.AllScreens.Length!=1||WindowState==FormWindowState.Minimized))Grant(false);
        };
        timer.Start();
        SystemEvents.SessionSwitch+=Switch;
        FormClosed+=(s,e)=>{
            timer.Stop();SystemEvents.SessionSwitch-=Switch;UnregisterHotKey(Handle,1);UnregisterHotKey(Handle,2);Finish("已退出");
        };
    }
    void FitBar(){
        int reserved=status.Margin.Horizontal+12;
        foreach(var b in new[]{stop,mouse})
            if(b.Visible||compact)reserved+=b.Width+b.Margin.Horizontal;
        status.Width=Math.Max(1,bar.ClientSize.Width-reserved);
    }
    bool TailConnected(){
        var selected=lan.SelectedItem as Lan;
        try{
            return selected!=null&&NetworkInterface.GetAllNetworkInterfaces().Any(n=>IsTail(n)&&n.OperationalStatus==OperationalStatus.Up&&
                n.GetIPProperties().UnicastAddresses.Any(u=>u.Address.Equals(selected.IP)));
        }catch(NetworkInformationException){return false;}
    }
    static bool IsTail(NetworkInterface a){
        return a.Name.Equals("Tailscale",StringComparison.OrdinalIgnoreCase)||a.Description.IndexOf("Tailscale",StringComparison.OrdinalIgnoreCase)>=0;
    }
    void Networks(){
        lan.Items.Clear();address.Text="";
        foreach(var a in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up).OrderByDescending(x=>x.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any)))
            .ThenByDescending(x=>x.NetworkInterfaceType==NetworkInterfaceType.Wireless80211).ThenBy(x=>x.Name)){
            if(IsTail(a)!=tail.Checked)continue;
            foreach(var u in a.GetIPProperties().UnicastAddresses){
                if(u.Address.AddressFamily==AddressFamily.InterNetwork && Session.Endpoint(u.Address)&&(!tail.Checked||Session.TailAddress(u.Address)))
                    lan.Items.Add(new Lan{IP=u.Address,Mask=u.IPv4Mask,Label=a.Name+(a.Name.IndexOf("WSL",StringComparison.OrdinalIgnoreCase)>=0||a.Name.StartsWith("VMware")?"（虚拟 · 手机勿选）":"")});
            }
        }
        if(lan.Items.Count>0)lan.SelectedIndex=0;
        foreach(Lan item in lan.Items)if(Session.Private(item.IP)){lan.SelectedItem=item;break;}
        lan.Enabled=hot&&lan.Items.Count>0;
        start.Enabled=hot&&(tail.Checked||lan.Items.Count>0);
        start.Text=tail.Checked&&lan.Items.Count==0?"检测网络":"等待连接";
        detail.Text=tail.Checked?(lan.Items.Count==0?"请安装并登录 Tailscale，再点检测。":"手机选「异地」，输入上方 100.x 地址。"):
            wan.Checked?"需已有可达路由，不能用此模式保持被控。":"手机请用 WLAN 地址，勿选 WSL。";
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
        if(current!=null)status.Text=(standby?"保持被控 · ":"")+current.Peer+(yes?"   可操作 · Ctrl + Shift + F12 急停":"   只读 · 已暂停操作");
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
        setupDeadline=null;standby=resumeInput=false;trusted=null;keep.Checked=false;keep.Enabled=!wan.Checked;fast.Enabled=!RemoteMode;
        var old=current;current=null;active=allowed=full=sessionReady=approved=false;pending=null;sequence=0;
        if(old!=null)old.Dispose();
        if(web!=null){web.Dispose();web=null;}
        TopMost=false;
        if(compact){
            compact=false;MinimumSize=normalMinimum;Bounds=normal;
        }
        home.Visible=true;stop.Visible=mouse.Visible=approve.Visible=false;
        quick.Enabled=localKey.Enabled=save.Enabled=access.Enabled=tail.Enabled=local.Enabled=wan.Enabled=true;access.Clear();
        lan.Enabled=hot&&lan.Items.Count>0;start.Enabled=hot&&(lan.Items.Count>0||tail.Checked);dial.Enabled=target.Enabled=true;
        qr.Visible=false;
        if(scan.Image!=null){scan.Image.Dispose();scan.Image=null;}
        if(qr.Image!=null){qr.Image.Dispose();qr.Image=null;}
        Pairing(false);code.Text="";if(!tail.Checked)detail.Text=Session.Configured?"手机请用 WLAN 地址，勿选 WSL。":"先保存本机密钥，才能接受连接。";status.Text=reason;
    }
    async void Begin(bool host){
        if(current!=null)return;
        if(tail.Checked){
            Networks();
            if(lan.Items.Count==0){
                status.Text="未检测到 Tailscale 网络 · 登录后再点检测";
                if(MessageBox.Show("需要两端安装并登录 Tailscale。打开 Windows 官方下载页？","异地连接",MessageBoxButtons.YesNo)==DialogResult.Yes){
                    try{System.Diagnostics.Process.Start("https://tailscale.com/download/windows");}catch{status.Text="请访问 tailscale.com/download/windows";}
                }
                return;
            }
        }
        var network=lan.SelectedItem as Lan;IPAddress ip=null;
        var key="";
        if(!host&&IPAddress.TryParse(target.Text.Trim(),out ip)&&key.Length==0&&Session.Endpoint(ip)){
            try{key=Session.PinFor(ip);}catch{status.Text="本地记录不可读，请核实设备后忘记此地址";return;}
        }
        if(host&&!Session.Configured){status.Text="请先设置访问密钥";return;}
        if(!host&&(ip==null&&!IPAddress.TryParse(target.Text.Trim(),out ip)||!Session.Endpoint(ip)||(!RemoteMode&&!Session.Private(ip))||(tail.Checked&&!Session.TailAddress(ip))||ip.ToString()!=target.Text.Trim())){
            status.Text="请检查 IPv4 地址与连接模式";return;
        }
        if(host&&(network==null||!hot))return;
        if(host&&!RemoteMode&&!Session.Private(network.IP)){status.Text="局域网模式请选择私网网卡";return;}
        if(host&&Session.RetryAfter>DateTime.UtcNow){status.Text="密钥连续错误，请在 30 秒后重试";return;}
        if(!host&&((key.Length==0&&access.Text.Length==0)||(access.Text.Length>0&&access.Text.Trim().Length<6))){status.Text="请输入至少 6 位的访问密钥";return;}
        standby=host&&keep.Checked&&!wan.Checked;
        keep.Enabled=fast.Enabled=false;
        var c=new Session(host){Remote=RemoteMode,Tail=tail.Checked,LocalTail=tail.Checked?network.IP:null,Tcp=RemoteMode||(host&&!fast.Checked),Secret=host?"":access.Text};current=c;code.Text="正在建立加密连接…";c.VerifyFirst=fp=>Verify(c,fp);Pairing(true);
        quick.Enabled=localKey.Enabled=save.Enabled=access.Enabled=tail.Enabled=local.Enabled=wan.Enabled=false;
        lan.Enabled=start.Enabled=dial.Enabled=target.Enabled=false;stop.Visible=true;
        status.Text="正在读取本机身份…";setupDeadline=DateTime.UtcNow.AddSeconds(100);
        try{
            var cert=await Task.Run(()=>Session.Identity());
            if(c!=current){cert.Dispose();return;}
            c.Certificate=cert;
            if(host){
                code.Text=network.IP+"  ·  "+(tail.Checked?"Tailscale":wan.Checked?"手动":"局域网")+"\n手机清联扫码，手动输入请核对底部图案";
                scan.Image=SetupImage(tail.Checked?"T":wan.Checked?"W":"L",network.IP,Session.Short(Session.Fingerprint(cert.RawData)));
                scan.Visible=true;
                qr.Image=Pattern(Session.Short(Session.Fingerprint(cert.RawData)));
                qr.Visible=true;
                status.Text="正在绑定 "+network.IP;
                Watch(c,network);
                await Task.Run(()=>c.Listen(network.IP,network.Mask));
            }else{
                status.Text="正在核对远端证书…";
                await Task.Run(()=>c.Dial(ip,key));
            }
            if(c!=current)return;
            scan.Visible=qr.Visible=false;sessionReady=true;
            code.Text=host?"连接请求   "+c.Peer+"\n请确认来自你信任的设备":"正在连接 "+c.Peer+"\n等待对方批准共享";
            status.Text=host?(c.Known?"已配对 · 请确认本次共享":"密钥已验证 · 请确认对方身份"):"等待共享";
            approve.Text=standby?"允许此设备在共享期间反复连接":c.Known?"允许本次共享":"信任此设备并选择画面";approve.Visible=host;
            setupDeadline=DateTime.UtcNow.AddSeconds(90);
            string msg=await Task.Run(()=>c.Read());
            if(c!=current)return;
            if(msg=="denied"){Finish("访问密钥不正确或已撤销，请重新输入");return;}
            if(!host&&msg=="direct2")c.Tcp=true;
            if(c.Tcp&&msg=="direct2"&&(!host||approved)){}
            else if(c.Tcp||!msg.StartsWith("sdp:")||(host&&!approved))throw new IOException();
            pending=c.Tcp?null:msg.Substring(4);
            if(host){if(c.Tcp)await web.ExecuteScriptAsync("beginDirect()");else Receive();}else{c.Remember();approved=true;ShowPage(c);}
            await Pump(c);
        }catch(Exception e){Lost(c,e);}
    }
    void Watch(Session c,Lan net){
        c.Listening=()=>BeginInvoke((Action)(()=>{
            if(current!=c)return;
            if(standby&&trusted==null)setupDeadline=null;
            status.Text=net.IP+" · TCP 47936 · "+(trusted!=null?"共享中，等待原设备重连":standby?"持续等待首次授权":"等待连接 100 秒");
        }));
        c.Accepted=()=>BeginInvoke((Action)(()=>{
            if(current!=c)return;
            if(trusted==null)setupDeadline=DateTime.UtcNow.AddSeconds(100);
            status.Text=(trusted==null?"":"共享中 · ")+"已收到 "+c.Peer+" 的连接 · 正在验证身份";
        }));
    }
    Task Pump(Session c){
        return Task.Run(()=>{c.Socket.ReceiveTimeout=15000;while(!c.Closed){string line=c.Read();if(line=="ping")continue;
                if(!c.Tcp||!line.StartsWith("d:")||line.Length>(c.Host?1500:2097152))throw new IOException();
                Invoke((Action)(()=>{if(c==current&&web!=null)web.ExecuteScriptAsync("deliver("+json.Serialize(line.Substring(2))+")");}));}});
    }
    void Lost(Session c,Exception error){
        if(c!=current)return;
        if(standby&&trusted!=null&&Desktop()&&web!=null){
            Rejoin(c);return;
        }
        if(standby&&trusted==null&&!sessionReady&&c.Socket!=null&&Desktop()){
            RetryWaiting(c);return;
        }
        var socket=error as SocketException;
        Finish(socket!=null&&socket.SocketErrorCode==SocketError.AddressAlreadyInUse?"端口 47936 已占用，请检查是否已打开清联":
            c.Host&&c.Peer==null?"未建立连接，请检查网卡地址、网段及端口 47936":
            "连接结束 · "+error.GetType().Name+" · 请检查身份、网络和模式");
    }
    async void RetryWaiting(Session c){
        c.Dispose();
        var delay=Session.RetryAfter-DateTime.UtcNow;
        status.Text=delay.TotalSeconds>0?"验证失败 · 30 秒后恢复等待":"连接未验证 · 即将恢复等待";
        await Task.Delay(Math.Max(1500,(int)delay.TotalMilliseconds+200));
        if(current!=c)return;
        Finish("恢复等待");keep.Checked=true;Begin(true);
    }
    async void Rejoin(Session old){
        var net=(Lan)lan.SelectedItem;
        if(active)resumeInput=allowed&&!Moved();
        active=allowed=false;mouse.Visible=false;sequence=0;
        var c=new Session(true){Tcp=true,Tail=tail.Checked,Remote=tail.Checked,RequiredProof=trusted};
        current=c;old.Dispose();
        status.Text="画面共享仍在继续 · 正在恢复等待";
        try{
            if(await web.ExecuteScriptAsync("park()")!="true")throw new IOException();
            if(current!=c)return;
            var cert=await Task.Run(()=>Session.Identity());
            if(current!=c){cert.Dispose();return;}
            c.Certificate=cert;
            Watch(c,net);
            bool retry=false;
            try{await Task.Run(()=>c.Listen(net.IP,net.Mask));}
            catch{
                if(c!=current)return;
                if(c.Socket==null)throw;
                retry=true;
            }
            if(retry){
                await Task.Delay(1500);
                if(current==c)Rejoin(c);
                return;
            }
            if(current!=c)return;
            if(!c.Known||c.Proof!=trusted||!Desktop())throw new IOException();
            c.Socket.ReceiveTimeout=15000;
            Transmit(c,"direct2");
            var reply=await Task.Run(()=>c.Read());
            if(current!=c)return;
            if(reply!="direct2"||await web.ExecuteScriptAsync("park()")!="true")throw new IOException();
            if(current!=c)return;
            await web.ExecuteScriptAsync("beginDirect()");
            try{await Pump(c);}catch(Exception e){Lost(c,e);}
        }catch{if(current==c)Finish("重连结束，请检查共享画面和网络");}
    }
    async void ShowPage(Session initial){
        try{
            home.Visible=false;status.Text=initial.Peer+"   只读 · 等待画面";
            screen=Screen.PrimaryScreen.Bounds;
            web=new WebView2{Dock=DockStyle.Fill};Controls.Add(web);web.BringToFront();
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearLinkDirect","WebView"));
            if(initial!=current)return;
            await web.EnsureCoreWebView2Async(env);
            if(initial!=current)return;
            var page=web;var core=web.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.IsStatusBarEnabled=false;
            core.NewWindowRequested+=(a,b)=>b.Handled=true;
            core.PermissionRequested+=(a,b)=>b.State=CoreWebView2PermissionState.Deny;
            core.ProcessFailed+=(a,b)=>{if(web==page)Finish("渲染进程退出");};
            core.WebMessageReceived+=(a,b)=>{
                var c=current;
                if(c==null||web!=page||b.Source!="https://clearlink.invalid/")return;
                string msg=b.TryGetWebMessageAsString();
                if(msg=="ready"){
                    web.ExecuteScriptAsync("init("+(c.Host?"true":"false")+","+json.Serialize(c.Peer)+","+(c.Tcp?"true":"false")+")");
                    if(!c.Host){Receive();if(c.Tcp)Transmit(c,"direct2");}
                }else if(msg=="screen"&&c.Host){full=Screen.AllScreens.Length==1;}
                else if(msg=="connected"||msg=="connected-audio"){
                    active=true;if(full){mouse.Visible=true;mouse.Text="允许操作";}
                    setupDeadline=null;
                    if(standby)trusted=c.Proof;
                    status.Text=(standby?"保持被控 · ":"")+c.Peer+(full?" · 只读 · 可在右侧允许操作":" · 只读 · 加密直连");
                    if(c.Host&&msg.Contains("audio"))TopMost=true;
                    if(resumeInput&&full&&!Moved()&&Screen.AllScreens.Length==1)Grant(true);
                    resumeInput=false;
                    if(c.Host&&!compact&&!msg.Contains("audio")){
                        if(WindowState!=FormWindowState.Normal)WindowState=FormWindowState.Normal;
                        normal=Bounds;normalMinimum=MinimumSize;compact=true;TopMost=true;MinimumSize=Size.Empty;
                        WindowState=FormWindowState.Normal;
                        ClientSize=new Size(Math.Min(screen.Width-(Width-ClientSize.Width),stop.Width*7),bar.Height+2);
                        FitBar();Location=new Point(Math.Max(0,(screen.Width-Width)/2),0);
                    }
                }else if(msg.StartsWith("d:")&&c.Tcp&&active){Forward(c,msg);}
                else if(msg=="direct2"||msg.StartsWith("sdp:"))Transmit(c,msg);
                else if(msg.StartsWith("end:"))BeginInvoke((Action)(()=>{if(page==web)Finish(msg.Substring(4));}));
                else if(msg.StartsWith("p ")||msg.StartsWith("t "))Input(msg);
            };
            Page.Open(core,env);
        }catch{if(current==initial)Finish("需要可用的 Microsoft Edge WebView2 运行环境");}
    }
    async void Forward(Session c,string msg){
        try{await Task.Run(()=>c.Send(msg));}catch(Exception e){Lost(c,e);}
    }
    void Receive(){
        if(web==null||pending==null)return;
        web.ExecuteScriptAsync("remote("+json.Serialize(pending)+")");pending=null;
    }
    async void Transmit(Session c,string msg){
        try{
            await Task.Run(()=>c.Send(msg));
            while(c==current){await Task.Delay(3500);if(c==current)await Task.Run(()=>c.Send("ping"));}
        }catch(Exception e){Lost(c,e);}
    }
}
}
