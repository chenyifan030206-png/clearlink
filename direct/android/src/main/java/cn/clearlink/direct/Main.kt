package cn.clearlink.direct

import android.app.Activity
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Bundle
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.text.InputType
import android.util.Base64
import android.view.*
import android.webkit.*
import android.widget.*
import java.io.*
import java.net.*
import java.security.*
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean
import javax.net.ssl.*
import org.json.JSONObject

class Main : Activity() {
    private val ink=Color.rgb(18,39,66)
    private val teal=Color.rgb(0,107,103)
    private lateinit var root: FrameLayout
    private lateinit var home: ScrollView
    private lateinit var status: TextView
    private lateinit var start: Button
    private lateinit var address: EditText
    private lateinit var pass: EditText
    private lateinit var tail: RadioButton
    private fun tailIP(ip:String):Boolean {
        val b=ip.split('.')
        return b.size==4&&b[0]=="100"&&(b[1].toIntOrNull()?:0) in 64..127
    }
    private var setup:Setup?=null
    private var refreshActions:()->Unit={}
    private lateinit var wan: RadioButton
    private val memory by lazy { getSharedPreferences("trusted",MODE_PRIVATE) }
    private var verifyDialog: android.app.AlertDialog?=null
    private var view: WebView?=null
    @Volatile private var session: Link?=null
    private fun dp(v:Int)=(v*resources.displayMetrics.density).toInt()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        root=FrameLayout(this)
        root.setBackgroundColor(Color.rgb(242,247,250))
        root.setOnApplyWindowInsetsListener { v,i ->
            v.setPadding(i.systemWindowInsetLeft,i.systemWindowInsetTop,i.systemWindowInsetRight,i.systemWindowInsetBottom);i
        }
        setContentView(root)
        home=ScrollView(this)
        val list=LinearLayout(this).apply { orientation=LinearLayout.VERTICAL;setPadding(dp(16),dp(22),dp(16),dp(24)) }
        home.addView(list)
        root.addView(home)
        fun add(v:View,space:Int){
            list.addView(v,LinearLayout.LayoutParams(-1,-2).apply { topMargin=dp(space) })
        }
        fun label(value:String,size:Int,top:Int):TextView {
            return TextView(this).apply { text=value;textSize=size.toFloat();setTextColor(ink);add(this,top) }
        }
        fun rounded(fill:Int,edge:Int)=GradientDrawable().apply {
            setColor(fill);cornerRadius=dp(14).toFloat();setStroke(dp(1),edge)
        }
        label("清联    ClearLink",26,0).apply{
            setTextColor(ink);setTypeface(null,android.graphics.Typeface.BOLD)
        }
        label("远程桌面   /   扫码配对 · 一键连接",14,5).setTextColor(teal)
        status=label("只扫描自己电脑上显示的清联二维码。",14,14)
        status.setTextColor(teal)
        val history=LinearLayout(this).apply{orientation=LinearLayout.VERTICAL;add(this,12)}
        val scan=Button(this).apply{
            text="扫码连接电脑";setTextColor(Color.WHITE);background=rounded(teal,teal);minHeight=dp(52)
            setOnClickListener{
                if(session!=null)return@setOnClickListener
                if(checkSelfPermission(android.Manifest.permission.CAMERA)==android.content.pm.PackageManager.PERMISSION_GRANTED)launchScan()
                else requestPermissions(arrayOf(android.Manifest.permission.CAMERA),15)
            };add(this,14)
        }
        val panel=LinearLayout(this).apply {
            orientation=LinearLayout.VERTICAL
            background=rounded(Color.WHITE,Color.rgb(223,232,238))
            setPadding(dp(14),dp(12),dp(14),dp(18));add(this,16)
        }
        fun row(v:View,top:Int){
            panel.addView(v,LinearLayout.LayoutParams(-1,-2).apply{topMargin=dp(top)})
        }
        fun caption(title:String,top:Int){
            row(TextView(this).apply{text=title;textSize=14f;setTextColor(ink)},top)
        }
        val modes=RadioGroup(this).apply{orientation=RadioGroup.HORIZONTAL}
        val local=RadioButton(this).apply{id=View.generateViewId();text="局域网";setTextColor(ink)}
        val remote=RadioButton(this).apply{id=View.generateViewId();text="手动";setTextColor(ink)}
        tail=RadioButton(this).apply{id=View.generateViewId();text="异地";setTextColor(teal)}
        for(item in listOf(local,tail,remote)){
            item.minHeight=dp(48);item.textSize=14f
            modes.addView(item,RadioGroup.LayoutParams(0,-2,if(item===local)1.22f else 1f))
        }
        modes.addOnLayoutChangeListener{_,l,_,r,_,_,_,_,_->
            val vertical=(r-l)<dp(262)*resources.configuration.fontScale.coerceAtLeast(1f)
            val orientation=if(vertical)RadioGroup.VERTICAL else RadioGroup.HORIZONTAL
            if(modes.orientation!=orientation){
                modes.orientation=orientation
                for(item in listOf(local,tail,remote))
                    item.layoutParams=if(vertical)RadioGroup.LayoutParams(-1,-2) else RadioGroup.LayoutParams(0,-2,if(item===local)1.22f else 1f)
            }
        }
        wan=remote
        modes.check(if(memory.getBoolean("tail",false))tail.id else if(memory.getBoolean("wan",false))remote.id else local.id)
        row(modes,0)
        caption("电脑地址",16)
        address=EditText(this).apply {
            setText(memory.getString("last",""));hint="输入电脑 IPv4 地址"
            inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            isSingleLine=true;row(this,7)
        }
        address.addTextChangedListener(object:android.text.TextWatcher{
            override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int){}
            override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int){}
            override fun afterTextChanged(s:android.text.Editable?){if(setup?.ip!=s.toString())setup=null}
        })
        val help=TextView(this).apply{setTextColor(teal);textSize=13f}
        row(help,8)
        fun explain(){
            help.text=when{
                tail.isChecked->"两端连接同一 Tailscale 网络，填写电脑清联显示的 100.x 地址。点此下载 Tailscale。"
                remote.isChecked->"仅用于已可达的手动 IPv4 地址。"
                else->"同一 Wi-Fi 填 WLAN 地址，使用手机流量请选择「异地」。"
            }
            help.setOnClickListener(if(tail.isChecked) View.OnClickListener {
                runCatching{startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW,android.net.Uri.parse("https://tailscale.com/download/android")))}
            } else null)
        }
        modes.setOnCheckedChangeListener{_,_->explain()};explain()
        caption("访问密钥",18)
        pass=EditText(this).apply {
            imeOptions=android.view.inputmethod.EditorInfo.IME_ACTION_GO
            setOnEditorActionListener{_,action,_->if(action==android.view.inputmethod.EditorInfo.IME_ACTION_GO&&session==null){connect();true}else false}
            hint="至少 6 位，已配对可留空"
            inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD
            importantForAutofill=View.IMPORTANT_FOR_AUTOFILL_NO;isSaveEnabled=false
            filters=arrayOf(android.text.InputFilter.LengthFilter(96));row(this,7)
        }
        for(field in listOf(address,pass)){
            field.setTextColor(ink);field.textSize=16f;field.setHintTextColor(Color.rgb(91,110,128))
            field.setPadding(dp(14),dp(14),dp(14),dp(14))
            field.background=rounded(Color.rgb(241,246,249),Color.rgb(218,229,236))
        }
        row(CheckBox(this).apply{
            text="显示密钥";setTextColor(teal)
            setOnCheckedChangeListener{_,visible->
                pass.transformationMethod=if(visible)null else android.text.method.PasswordTransformationMethod.getInstance()
                pass.setSelection(pass.length())
            }
            pass.addTextChangedListener(object:android.text.TextWatcher{
                override fun beforeTextChanged(s:CharSequence?,start:Int,count:Int,after:Int){}
                override fun onTextChanged(s:CharSequence?,start:Int,before:Int,count:Int){}
                override fun afterTextChanged(s:android.text.Editable?){if(s.isNullOrEmpty())isChecked=false}
            })
        },4)
        start=Button(this).apply {
            text="连接电脑";setTextColor(Color.WHITE);background=rounded(teal,teal);minHeight=dp(54)
            setOnClickListener { if(session==null)connect() else stop("已断开") };row(this,8)
        }
        refreshActions={scan.isEnabled=session==null}
        fun refresh(){
            history.removeAllViews()
            val ips=memory.all.keys.filter{it.startsWith("pin-")}.map{it.drop(4)}.sortedBy{it!=memory.getString("last","")}
            if(ips.isEmpty()){history.visibility=View.GONE;return}
            history.visibility=View.VISIBLE
            history.addView(TextView(this).apply{text="轻点设备即可连接";textSize=17f;setTextColor(ink)})
            ips.forEach{ip->
                val line=LinearLayout(this).apply{orientation=LinearLayout.HORIZONTAL;gravity=Gravity.CENTER_VERTICAL}
                val mode=memory.getBoolean("mode-"+ip,false)
                val vpn=memory.getBoolean("tail-"+ip,false)
                val device=Button(this).apply{
                    minHeight=dp(64);isAllCaps=false;textSize=15f
                    gravity=Gravity.START or Gravity.CENTER_VERTICAL
                    setPadding(dp(14),dp(10),dp(10),dp(10))
                    text=ip+"\n连接  ·  "+if(vpn)"Tailscale" else if(mode)"手动" else "局域网";setTextColor(ink)
                    background=rounded(Color.WHITE,Color.LTGRAY)
                    setOnClickListener{
                        if(session==null){
                            setup=null;address.setText(ip);pass.text.clear();modes.check(if(vpn)tail.id else if(mode)remote.id else local.id)
                            home.scrollTo(0,0);connect()
                        }
                    }
                }
                line.addView(device,LinearLayout.LayoutParams(0,-2,1f))
                line.addView(Button(this).apply{
                    minWidth=dp(64);minHeight=dp(48);text="忘记";setTextColor(teal);background=null
                    setOnClickListener{
                        if(session!=null)return@setOnClickListener
                        android.app.AlertDialog.Builder(this@Main).setTitle("忘记 "+ip+"？")
                        .setMessage("下次连接需要重新核对图案。要撤销信任，请在被控端改密。")
                        .setNegativeButton("取消",null).setPositiveButton("忘记"){_,_->
                            memory.edit().remove("pin-"+ip).remove("mode-"+ip).remove("tail-"+ip).apply()
                            if(address.text.toString()==ip){address.text.clear();pass.text.clear()}
                            if(memory.getString("last","")==ip)memory.edit().remove("last").apply()
                            refresh()
                        }.show()
                    }
                })
                history.addView(line,LinearLayout.LayoutParams(-1,-2).apply{topMargin=dp(10)})
            }
        }
        refresh()
        refreshHistory={refresh();local.isEnabled=true}
        localButton=local
        label("异地连接期间请保持 Tailscale 开启。离开清联会断开当前画面。",13,18)
    }
    private fun launchScan(){startActivityForResult(android.content.Intent(this,Scan::class.java),15)}
    override fun onRequestPermissionsResult(code:Int,permissions:Array<out String>,results:IntArray){
        super.onRequestPermissionsResult(code,permissions,results)
        if(code==15&&results.firstOrNull()==android.content.pm.PackageManager.PERMISSION_GRANTED)launchScan()
        else status.text="相机未授权，仍可手动连接。"
    }
    override fun onActivityResult(request:Int,result:Int,data:android.content.Intent?){
        super.onActivityResult(request,result,data)
        if(request!=15||session!=null)return
        val q=Setup.parse(data?.getStringExtra("setup").orEmpty())
        if(result!=RESULT_OK||q==null){status.text="未完成扫码，可重新扫描或手动连接";return}
        val saved=memory.getString("pin-"+q.ip,"").orEmpty()
        if(saved.isNotEmpty()&&saved!=q.pin){status.text="设备身份与已配对记录不符，已阻止连接";return}
        pass.text.clear();address.setText(q.ip);setup=q
        when(q.mode){"T"->tail;"W"->wan;else->localButton}.isChecked=true
        if(saved.isNotEmpty()){connect();return}
        status.text="已识别 "+q.ip+"，请输入电脑的访问密钥"
        pass.requestFocus()
        pass.post{getSystemService(android.view.inputmethod.InputMethodManager::class.java)?.showSoftInput(pass,1)}
    }
    private lateinit var localButton:RadioButton
    private var refreshHistory:()->Unit={}
    private fun connect(){
        val ip=address.text.toString().trim()
        val bytes=ip.split('.').mapNotNull{it.toIntOrNull()}
        val saved=memory.getString("pin-"+ip,"").orEmpty()
        val scanned=setup?.takeIf{it.ip==ip&&it.mode==(if(tail.isChecked)"T" else if(wan.isChecked)"W" else "L")}
        if(scanned!=null&&saved.isNotEmpty()&&saved!=scanned.pin){status.text="设备身份变更，已阻止连接";return}
        val key=scanned?.pin?:saved
        if(bytes.size!=4||bytes.any {it !in 0..255}||bytes.joinToString(".")!=ip||
            bytes[0] !in 1..223||bytes[0]==127||(bytes[0]==169&&bytes[1]==254)||
            (!wan.isChecked&&!tail.isChecked&&!InetAddress.getByAddress(bytes.map {it.toByte()}.toByteArray()).isSiteLocalAddress)){
            status.text="请检查 IPv4 地址和连接模式";return
        }
        if(tail.isChecked&&!tailIP(ip)){status.text="请填电脑的 Tailscale 地址，不能填 WLAN 或 WSL 地址";return}
        if((saved.isEmpty()||pass.text.isNotEmpty())&&pass.text.toString().trim().length<6){
            status.text="访问密钥至少 6 位";return
        }
        start.text="断开";address.isEnabled=false;status.text="正在连接 $ip · TCP 47936…"
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        val link=Link(ip,key,pass.text.toString(),wan.isChecked||tail.isChecked,tail.isChecked)
        pass.text.clear();pass.isEnabled=false;tail.isEnabled=false;wan.isEnabled=false;localButton.isEnabled=false
        setup=null;session=link;refreshActions()
        Thread {link.run()}.start()
    }
    private fun stop(reason:String){
        val old=session
        session=null;old?.close();refreshActions()
        view?.let {root.removeView(it);it.destroy()};view=null
        home.visibility=View.VISIBLE
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        tail.isEnabled=true;wan.isEnabled=true;pass.isEnabled=true;status.text=reason;start.text="重新连接";address.isEnabled=true;verifyDialog?.dismiss();verifyDialog=null;refreshHistory()
    }
    override fun onStop(){if(session!=null)stop("已离开应用，连接关闭");super.onStop()}
    @Deprecated("system back")
    override fun onBackPressed(){if(session!=null)stop("已断开") else finish()}

    private fun show(l:Link,offer:String){
        val w=WebView(this);view=w;home.visibility=View.GONE;root.addView(w)
        w.settings.apply {
            javaScriptEnabled=true;allowFileAccess=false;allowContentAccess=false
            mediaPlaybackRequiresUserGesture=false;domStorageEnabled=false
            mixedContentMode=WebSettings.MIXED_CONTENT_NEVER_ALLOW
        }
        w.webViewClient=object:WebViewClient(){
            override fun shouldOverrideUrlLoading(v:WebView,r:WebResourceRequest)=true
            override fun shouldInterceptRequest(v:WebView,r:WebResourceRequest)=
                WebResourceResponse("text/plain","utf-8",ByteArrayInputStream(byteArrayOf()))
            override fun onRenderProcessGone(v:WebView,detail:RenderProcessGoneDetail):Boolean{
                if(session===l)stop("系统 WebView 已退出");return true
            }
        }
        w.addJavascriptInterface(object{
            @JavascriptInterface fun post(message:String){
                if(session!==l)return
                when{
                    message=="ready"->l.ui{
                        if(l.tcp){
                            w.evaluateJavascript("init(false,"+JSONObject.quote(l.ip)+",true)",null)
                            l.answer("direct2")
                        }else w.evaluateJavascript("init(false,"+JSONObject.quote(l.ip)+");remote("+JSONObject.quote(offer)+")",null)
                    }
                    message.startsWith("d:")&&l.tcp->l.forward(message)
                    message.startsWith("sdp:")->l.answer(message)
                    message.startsWith("end:")->l.ui{stop(message.drop(4))}
                }
            }
        },"Direct")
        val page=assets.open("live.html").bufferedReader().use {it.readText()}
        w.loadDataWithBaseURL("https://clearlink.invalid/",page,"text/html","utf-8",null)
    }

    private fun hash(bytes:ByteArray)=MessageDigest.getInstance("SHA-256").digest(bytes).joinToString(""){"%02X".format(it)}
    private fun b64(b:ByteArray)=Base64.encodeToString(b,Base64.NO_WRAP)
    private inner class Link(val ip:String,var key:String,var secret:String,val remote:Boolean,val vpn:Boolean){
        var tcp=false
        private val raw=Socket()
        private val closed=AtomicBoolean()
        private val answered=AtomicBoolean()
        private val sender=Executors.newSingleThreadScheduledExecutor()
        private lateinit var out:DataOutputStream
        fun ui(f:()->Unit)=runOnUiThread{if(session===this)f()}
        fun close(){closed.set(true);sender.shutdownNow();runCatching{raw.close()}}
        private fun send(s:String){
            val data=s.toByteArray()
            require(data.size in 1..65536)
            out.writeInt(data.size);out.write(data);out.flush()
        }
        fun forward(value:String){
            if(closed.get()||value.length>1500)return
            sender.execute{try{send(value)}catch(e:Exception){ui{stop("传输中断")}}}
        }
        fun answer(s:String){
            if(!answered.compareAndSet(false,true)||closed.get())return
            sender.execute{
                try{
                    send(s)
                    sender.scheduleWithFixedDelay({
                        try{send("ping")}catch(e:Exception){ui{stop("直连已中断")}}
                    },3500,3500,java.util.concurrent.TimeUnit.MILLISECONDS)
                }catch(e:Exception){ui{stop("直连已中断")}}
            }
        }
        private fun confirm(fp:String):Boolean{
            val result=java.util.concurrent.CountDownLatch(1)
            val confirmed=AtomicBoolean()
            ui{
                val colors=intArrayOf(Color.rgb(20,38,63),Color.rgb(0,111,99),Color.rgb(236,154,58),Color.rgb(204,224,233))
                val pattern=object:View(this@Main){
                    override fun onDraw(canvas:android.graphics.Canvas){
                        val pen=android.graphics.Paint()
                        val cell=dp(20).toFloat()
                        for(i in 0..63){
                            val n=fp[i/2].digitToInt(16)
                            pen.color=colors[(if(i%2==0)n shr 2 else n) and 3]
                            val x=(width-8*cell)/2+(i%8)*cell
                            val y=(i/8)*cell
                            canvas.drawRect(x,y,x+cell-dp(2),y+cell-dp(2),pen)
                        }
                    }
                }
                val frame=FrameLayout(this@Main)
                frame.addView(pattern,FrameLayout.LayoutParams(-1,dp(160)))
                verifyDialog=android.app.AlertDialog.Builder(this@Main).setTitle("首次连接")
                    .setMessage("请与共享电脑上的图案对照。仅在一致时发送密钥。")
                    .setView(frame).setPositiveButton("一致，继续"){_,_->confirmed.set(true)}
                    .setNegativeButton("取消",null).setOnDismissListener{result.countDown()}.show()
            }
            return result.await(65,java.util.concurrent.TimeUnit.SECONDS)&&confirmed.get()&&!closed.get()
        }
        fun run(){
            var phase=if(vpn)"请检查两端 Tailscale 已连接同一网络、电脑已等待及 TCP 47936 权限" else if(remote)"无法连接，请检查 TCP 47936、路由与电脑等待状态" else "未连到 $ip 端口 47936，请用电脑 WLAN 地址，检查同一 Wi-Fi、访客隔离和等待状态"
            try{
                val trust=object:X509TrustManager{
                    override fun getAcceptedIssuers()=emptyArray<X509Certificate>()
                    override fun checkClientTrusted(chain:Array<X509Certificate>,type:String){throw CertificateException()}
                    override fun checkServerTrusted(chain:Array<X509Certificate>,type:String){
                        if(chain.size!=1)throw CertificateException("chain")
                        chain[0].checkValidity();chain[0].verify(chain[0].publicKey)
                        val fp=hash(chain[0].encoded).take(32)
                        if(key.isEmpty()&&confirm(fp))key=fp
                        if(key!=fp)throw CertificateException("identity")
                    }
                }
                val ctx=SSLContext.getInstance("TLS")
                ctx.init(null,arrayOf<TrustManager>(trust),SecureRandom())
                raw.tcpNoDelay=true;raw.soTimeout=12000
                raw.connect(InetSocketAddress(InetAddress.getByName(ip),47936),8000)
                phase="设备身份未确认，请检查设备与时间。身份变更时请先核实来源。"
                if(vpn){
                    phase="连接没有使用 Tailscale 地址，请检查手机 VPN"
                    require(tailIP(raw.localAddress.hostAddress.orEmpty()))
                }
                ui{status.text="已连到电脑，正在核对身份…"}
                val tls=ctx.socketFactory.createSocket(raw,ip,47936,true) as SSLSocket
                tls.enabledProtocols=arrayOf("TLSv1.2");tls.startHandshake()
                val input=DataInputStream(tls.inputStream);out=DataOutputStream(tls.outputStream)
                fun read():String{
                    val n=input.readInt();require(n in 1..2097152)
                    return String(ByteArray(n).also{input.readFully(it)},Charsets.UTF_8)
                }
                val challenge=read()
                require(challenge.startsWith("ClearLink/2/controller/"+hash(tls.session.peerCertificates[0].encoded)+"/")&&challenge.length<160)
                phase="无法生成设备身份"
                val ks=KeyStore.getInstance("AndroidKeyStore").apply{load(null)}
                val alias="ClearLink.Direct.sign.v1"
                if(!ks.containsAlias(alias)){
                    val gen=KeyPairGenerator.getInstance("RSA","AndroidKeyStore")
                    gen.initialize(KeyGenParameterSpec.Builder(alias,KeyProperties.PURPOSE_SIGN or KeyProperties.PURPOSE_VERIFY)
                        .setKeySize(2048).setDigests(KeyProperties.DIGEST_SHA256)
                        .setSignaturePaddings(KeyProperties.SIGNATURE_PADDING_RSA_PKCS1).build())
                    gen.generateKeyPair()
                }
                val cert=ks.getCertificate(alias).encoded
                val signer=Signature.getInstance("SHA256withRSA")
                signer.initSign(ks.getKey(alias,null) as PrivateKey);signer.update(challenge.toByteArray(Charsets.US_ASCII))
                send("CL2|"+b64(cert)+"|"+b64(signer.sign())+"|"+b64(secret.toByteArray())+"|"+if(remote)"wan" else "lan")
                secret=""
                phase="共享未开始，请检查双方连接模式是否一致"
                ui{status.text="等待电脑端同意共享…"}
                tls.soTimeout=100000
                val offer=read()
                if(offer=="denied"){phase="密钥不正确或信任已撤销，请重新输入";return ui{stop(phase)}}
                tcp=offer=="direct2"
                require(tcp||(!remote&&offer.startsWith("sdp:")))
                memory.edit().putString("pin-"+ip,key).putString("last",ip).putBoolean("wan",remote).putBoolean("tail",vpn).putBoolean("tail-"+ip,vpn).putBoolean("mode-"+ip,remote).apply()
                ui{show(this,offer.drop(4))}
                tls.soTimeout=15000
                phase="电脑端已断开，或网络不可达"
                while(!closed.get()){
                    val msg=read()
                    if(msg=="ping")continue
                    require(tcp&&msg.startsWith("d:"))
                    ui{view?.evaluateJavascript("deliver("+JSONObject.quote(msg.substring(2))+")",null)}
                }
            }catch(e:Exception){ui{stop(phase)}}finally{close()}
        }
    }
}
