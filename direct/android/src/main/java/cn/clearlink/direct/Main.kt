package cn.clearlink.direct

import android.app.Activity
import android.graphics.Color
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
        label("清联   /   Direct",29,0)
        label("电脑共享 · 本地加密直连",16,8)
        label("1    电脑端选择网卡，点击「等待连接」",15,32)
        address=EditText(this).apply { hint="私网 IPv4 或粘贴扫码结果";inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS;isSingleLine=true;add(this,12) }
        label("2    输入 8 组指纹，粘贴扫码结果可跳过",15,24)
        pin=EditText(this).apply {
            hint="每组 4 位，空格可省略"
            inputType=InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_CAP_CHARACTERS or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
            setTextIsSelectable(false);add(this,10)
        }
        start=Button(this).apply {
            text="核验并连接";setTextColor(Color.WHITE);setBackgroundColor(teal)
            setOnClickListener { if(session==null) connect() else stop("已断开") };add(this,22)
        }
        status=label("连接后，请在电脑上核对本机指纹。仅连接本人持有或获得授权的设备。",16,20)
        status.setTextColor(teal)
        label("不使用账号、中继或外部地址查询。双方需在同一局域网。离开应用将结束会话。",14,28)
    }
    private fun connect(){
        val text=address.text.toString().trim()
        val ip=text.substringBefore('#')
        if(text.contains('#')){
            address.setText(ip)
            pin.setText(text.substringAfter('#'))
        }
        val bytes=ip.split('.').mapNotNull{it.toIntOrNull()}
        val key=pin.text.toString().replace(" ","").trim().uppercase()
        if(bytes.size!=4||bytes.any {it !in 0..255}||bytes.joinToString(".")!=ip||
            !InetAddress.getByAddress(bytes.map {it.toByte()}.toByteArray()).isSiteLocalAddress||
            !Regex("[0-9A-F]{32}").matches(key)){
            status.text="请检查私网 IPv4 地址和 32 位十六进制指纹";return
        }
        start.text="断开";pin.isEnabled=false;address.isEnabled=false;status.text="正在验证电脑身份…"
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        session=Link(ip,key).also { l -> Thread { l.run() }.start() }
    }
    private fun stop(reason:String){
        val old=session
        session=null;old?.close()
        view?.let {root.removeView(it);it.destroy()};view=null
        home.visibility=View.VISIBLE
        window.clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        status.text=reason;start.text="重新连接";address.isEnabled=true;pin.isEnabled=true;pin.text.clear()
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
                        w.evaluateJavascript("init(false,"+JSONObject.quote(l.ip)+");remote("+JSONObject.quote(offer)+")",null)
                    }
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
    private inner class Link(val ip:String,val key:String){
        private val raw=Socket()
        private val closed=AtomicBoolean()
        private val answered=AtomicBoolean()
        private val sender=Executors.newSingleThreadExecutor()
        private lateinit var out:DataOutputStream
        fun ui(f:()->Unit)=runOnUiThread{if(session===this)f()}
        fun close(){closed.set(true);sender.shutdownNow();runCatching{raw.close()}}
        private fun send(s:String){
            val data=s.toByteArray()
            require(data.size in 1..65536)
            out.writeInt(data.size);out.write(data);out.flush()
        }
        fun answer(s:String){
            if(!answered.compareAndSet(false,true)||closed.get())return
            sender.execute{
                try{
                    send(s)
                    while(!closed.get()){Thread.sleep(3500);send("ping")}
                }catch(e:Exception){ui{stop("直连已中断")}}
            }
        }
        fun run(){
            var phase="无法连接，请核对同一网段、电脑防火墙和等待状态"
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
                    val n=input.readInt();require(n in 1..65536)
                    return String(ByteArray(n).also{input.readFully(it)},Charsets.UTF_8)
                }
                val challenge=read()
                require(challenge.startsWith("ClearLink/1/controller/"+hash(tls.session.peerCertificates[0].encoded)+"/")&&challenge.length<160)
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
                send("CL1|"+b64(cert)+"|"+b64(signer.sign()))
                phase="共享未开始，或对方已断开"
                ui{status.text="请在电脑上逐组核对本机指纹\n"+hash(cert).take(32).chunked(4).joinToString(" ")+"\n等待对方选择共享画面…"}
                tls.soTimeout=100000
                val offer=read();require(offer.startsWith("sdp:"))
                ui{show(this,offer.drop(4))}
                tls.soTimeout=15000
                phase="电脑端已断开，或网络不可达"
                while(!closed.get())require(read()=="ping")
            }catch(e:Exception){ui{stop(phase)}}finally{close()}
        }
    }
}
