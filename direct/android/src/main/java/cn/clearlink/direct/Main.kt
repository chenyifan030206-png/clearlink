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
    private lateinit var wan: CheckBox
    private val memory by lazy { getSharedPreferences("trusted",MODE_PRIVATE) }
    private lateinit var pin: EditText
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
        val list=LinearLayout(this).apply { orientation=LinearLayout.VERTICAL;setPadding(dp(24),dp(36),dp(24),dp(24)) }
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
        label("清联    Direct",28,0).apply{
            setTextColor(Color.WHITE);background=rounded(ink,ink)
            setPadding(dp(20),dp(17),dp(20),dp(17))
        }
        label("连接电脑",19,20).setTextColor(teal)
        wan=CheckBox(this).apply{
            text="异地直连  ·  已有路由或手动公网地址"
            isChecked=memory.getBoolean("wan",false);add(this,18)
        }
        label("目标地址    ·    两端选择相同模式",14,14)
        address=EditText(this).apply { setText(memory.getString("last",""));hint="IPv4 地址或粘贴扫码结果";inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS;isSingleLine=true;add(this,12) }
        label("首次配对    ·    扫码后可跳过指纹",15,24)
        pin=EditText(this).apply {
            hint="每组 4 位，空格可省略"
            inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            setTextIsSelectable(false);add(this,10)
        }
        pass=EditText(this).apply {
            hint="访问密钥  ·  已配对可留空"
            inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_PASSWORD
            importantForAutofill=View.IMPORTANT_FOR_AUTOFILL_NO
            isSaveEnabled=false;add(this,10)
        }
        for(field in listOf(address,pin,pass)){
            field.setTextColor(ink);field.textSize=16f
            field.setPadding(dp(14),dp(13),dp(14),dp(13))
            field.background=rounded(Color.WHITE,Color.rgb(209,221,231))
        }
        if(memory.all.keys.any{it.startsWith("pin-")}){
            add(Button(this).apply{
                text="选择已配对电脑";setTextColor(teal);background=rounded(Color.WHITE,teal)
                setOnClickListener{
                    if(session!=null)return@setOnClickListener
                    val ips=memory.all.keys.filter{it.startsWith("pin-")}.map{it.drop(4)}.sorted()
                    android.app.AlertDialog.Builder(this@Main).setTitle("已配对设备")
                        .setItems(ips.map{it+"   ·   "+memory.getString("pin-"+it,"")!!.take(8)}.toTypedArray()){_,index->
                            address.setText(ips[index]);pin.text.clear();pass.text.clear()
                            wan.isChecked=memory.getBoolean("mode-"+ips[index],false)
                        }.show()
                }
            },14)
        }
        start=Button(this).apply {
            text="连接设备";setTextColor(Color.WHITE);background=rounded(teal,teal);minHeight=dp(54)
            setOnClickListener { if(session==null) connect() else stop("已断开") };add(this,22)
        }
        status=label("连接后，请在电脑上核对本机指纹。仅连接本人持有或获得授权的设备。",16,20)
        status.setTextColor(teal)
        label("已配对的地址可免输密钥。离开应用即断开。异地需 TCP 47936 可达，不使用中继。",14,18)
        add(Button(this).apply{
            text="忘记此地址"
            setOnClickListener{
                val ip=address.text.toString().trim().substringBefore('#')
                memory.edit().remove("pin-"+ip).remove("last").apply()
                address.text.clear();pin.text.clear();pass.text.clear()
                status.text="已移除本地记录。要撤销设备信任，请在电脑端改密。"
            }
        },16)
    }
    private fun connect(){
        val text=address.text.toString().trim()
        val ip=text.substringBefore('#')
        if(text.contains('#')){
            address.setText(ip)
            pin.setText(text.substringAfter('#'))
        }
        val bytes=ip.split('.').mapNotNull{it.toIntOrNull()}
        val key=pin.text.toString().replace(" ","").trim().uppercase().ifEmpty{memory.getString("pin-"+ip,"").orEmpty()}
        if(bytes.size!=4||bytes.any {it !in 0..255}||bytes.joinToString(".")!=ip||
            bytes[0] !in 1..223||bytes[0]==127||(bytes[0]==169&&bytes[1]==254)||
            (!wan.isChecked&&!InetAddress.getByAddress(bytes.map {it.toByte()}.toByteArray()).isSiteLocalAddress)||
            !Regex("[0-9A-F]{32}").matches(key)){
            status.text="检查 IPv4 与模式，首次连接需 32 位电脑指纹";return
        }
        start.text="断开";pin.isEnabled=false;address.isEnabled=false;status.text="正在验证电脑身份…"
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        val link=Link(ip,key,pass.text.toString(),wan.isChecked)
        pass.text.clear();pass.isEnabled=false;wan.isEnabled=false
        session=link
        Thread {link.run()}.start()
    }
    private fun stop(reason:String){
        val old=session
        session=null;old?.close()
        view?.let {root.removeView(it);it.destroy()};view=null
        home.visibility=View.VISIBLE
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        wan.isEnabled=true;pass.isEnabled=true;status.text=reason;start.text="重新连接";address.isEnabled=true;pin.isEnabled=true;pin.text.clear()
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
                        if(l.remote){
                            w.evaluateJavascript("init(false,"+JSONObject.quote(l.ip)+",true)",null)
                            l.answer("direct2")
                        }else w.evaluateJavascript("init(false,"+JSONObject.quote(l.ip)+");remote("+JSONObject.quote(offer)+")",null)
                    }
                    message.startsWith("d:")&&l.remote->l.forward(message)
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
    private inner class Link(val ip:String,val key:String,var secret:String,val remote:Boolean){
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
        fun run(){
            var phase=if(remote)"无法连接，请检查 TCP 47936、路由与电脑等待状态" else "无法连接，请核对同一网段、电脑防火墙和等待状态"
            try{
                val trust=object:X509TrustManager{
                    override fun getAcceptedIssuers()=emptyArray<X509Certificate>()
                    override fun checkClientTrusted(chain:Array<X509Certificate>,type:String){throw CertificateException()}
                    override fun checkServerTrusted(chain:Array<X509Certificate>,type:String){
                        if(chain.size!=1||hash(chain[0].encoded).take(32)!=key)throw CertificateException("pin")
                        chain[0].checkValidity();chain[0].verify(chain[0].publicKey)
                    }
                }
                val ctx=SSLContext.getInstance("TLS")
                ctx.init(null,arrayOf<TrustManager>(trust),SecureRandom())
                raw.tcpNoDelay=true;raw.soTimeout=12000
                raw.connect(InetSocketAddress(InetAddress.getByName(ip),47936),8000)
                phase="电脑证书验证失败，请重新核对指纹和设备时间"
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
                ui{status.text="请在电脑上逐组核对本机指纹\n"+hash(cert).take(32).chunked(4).joinToString(" ")+"\n等待对方选择共享画面…"}
                tls.soTimeout=100000
                val offer=read()
                if(offer=="denied"){phase="密钥不正确或信任已撤销，请重新输入";return ui{stop(phase)}}
                require(if(remote)offer=="direct2" else offer.startsWith("sdp:"))
                memory.edit().putString("pin-"+ip,key).putString("last",ip).putBoolean("wan",remote).putBoolean("mode-"+ip,remote).apply()
                ui{show(this,offer.drop(4))}
                tls.soTimeout=15000
                phase="电脑端已断开，或网络不可达"
                while(!closed.get()){
                    val msg=read()
                    if(msg=="ping")continue
                    require(remote&&msg.startsWith("d:"))
                    ui{view?.evaluateJavascript("deliver("+JSONObject.quote(msg.substring(2))+")",null)}
                }
            }catch(e:Exception){ui{stop(phase)}}finally{close()}
        }
    }
}
