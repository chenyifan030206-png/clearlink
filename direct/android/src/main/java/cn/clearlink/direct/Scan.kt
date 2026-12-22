@file:Suppress("DEPRECATION")
package cn.clearlink.direct

import android.app.Activity
import android.content.Intent
import android.graphics.ImageFormat
import android.hardware.Camera
import android.os.Bundle
import android.view.*
import android.widget.*
import com.google.zxing.*
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeReader

// Decode only ClearLink setup data. Never launch a URL or persist camera frames.
data class Setup(val mode:String,val ip:String,val pin:String){
    companion object {
        fun parse(text:String):Setup? {
            if(text.length>64)return null
            val f=text.split('|')
            if(f.size!=4||f[0]!="CL15"||f[1] !in listOf("T","L","W")||!Regex("[0-9A-F]{32}").matches(f[3]))return null
            val b=f[2].split('.').map{it.toIntOrNull()?:return null}
            if(b.size!=4||b.any{it !in 0..255}||b.joinToString(".")!=f[2]||
                b[0] !in 1..223||b[0]==127||(b[0]==169&&b[1]==254))return null
            if(f[1]=="T"&&(b[0]!=100||b[1] !in 64..127))return null
            if(f[1]=="L"&&!(b[0]==10||b[0]==172&&b[1] in 16..31||b[0]==192&&b[1]==168))return null
            return Setup(f[1],f[2],f[3])
        }
    }
}

class Scan:Activity(),SurfaceHolder.Callback {
    private lateinit var preview:SurfaceView
    private var camera:Camera?=null
    private val worker=java.util.concurrent.Executors.newSingleThreadExecutor()
    private var running=false
    override fun onCreate(state:Bundle?){
        super.onCreate(state)
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        val frame=FrameLayout(this)
        preview=SurfaceView(this)
        frame.addView(preview);preview.holder.addCallback(this)
        frame.addView(Button(this).apply{
            text="对准自己电脑上的清联二维码   ·   取消"
            setOnClickListener{finish()}
        },FrameLayout.LayoutParams(-1,-2,Gravity.CENTER_HORIZONTAL or Gravity.BOTTOM).apply{bottomMargin=(56*resources.displayMetrics.density).toInt()})
        setContentView(frame)
    }
    override fun onResume(){super.onResume();running=true;openCamera()}
    override fun onPause(){running=false;releaseCamera();super.onPause()}
    override fun onDestroy(){worker.shutdownNow();super.onDestroy()}
    override fun surfaceCreated(h:SurfaceHolder){openCamera()}
    override fun surfaceChanged(h:SurfaceHolder,format:Int,width:Int,height:Int){}
    override fun surfaceDestroyed(h:SurfaceHolder){releaseCamera()}
    private fun releaseCamera(){
        val c=camera?:return
        camera=null
        runCatching{c.stopPreview()};c.release()
    }
    private fun openCamera(){
        if(!running||camera!=null||!preview.holder.surface.isValid)return
        try{
            val info=Camera.CameraInfo()
            val id=(0 until Camera.getNumberOfCameras()).first{Camera.getCameraInfo(it,info);info.facing==Camera.CameraInfo.CAMERA_FACING_BACK}
            val c=Camera.open(id);camera=c
            val params=c.parameters
            val size=params.supportedPreviewSizes.minByOrNull{kotlin.math.abs(it.width-1280)+kotlin.math.abs(it.height-720)}!!
            params.setPreviewSize(size.width,size.height);params.previewFormat=ImageFormat.NV21
            if(Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE in params.supportedFocusModes)
                params.focusMode=Camera.Parameters.FOCUS_MODE_CONTINUOUS_PICTURE
            c.parameters=params
            c.setDisplayOrientation((info.orientation-windowManager.defaultDisplay.rotation*90+360)%360)
            c.setPreviewDisplay(preview.holder);c.startPreview()
            read(c,size.width,size.height)
        }catch(e:Exception){finish()}
    }
    private fun read(c:Camera,w:Int,h:Int){
        if(camera!==c||isFinishing)return
        c.setOneShotPreviewCallback{bytes,_->
            if(camera!==c||isFinishing)return@setOneShotPreviewCallback
            worker.execute{
                val result=runCatching{
                    val y=PlanarYUVLuminanceSource(bytes,w,h,0,0,w,h,false)
                    QRCodeReader().decode(BinaryBitmap(HybridBinarizer(y))).text
                }.getOrNull()
                runOnUiThread{
                    if(camera===c&&!isFinishing){
                        if(result!=null&&Setup.parse(result)!=null){
                            setResult(RESULT_OK,Intent().putExtra("setup",result));finish()
                        }else preview.postDelayed({read(c,w,h)},120)
                    }
                }
            }
        }
    }
}
