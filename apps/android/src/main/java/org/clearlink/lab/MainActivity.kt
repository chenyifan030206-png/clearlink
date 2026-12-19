package org.clearlink.lab

import android.media.*
import android.os.Bundle
import android.view.SurfaceView
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicLong

class MainActivity : ComponentActivity() {
    private external fun policyTest(): Boolean
    private val worker = Executors.newSingleThreadExecutor()
    private val generation = AtomicLong()
    private var status by mutableStateOf("仅播放内置测试图，无屏幕采集或远程输入。")
    private lateinit var screen: SurfaceView

    private fun stopPreview() {
        generation.incrementAndGet()
        status = "已停止 · 等待重新授权"
    }

    override fun onPause() { stopPreview(); super.onPause() }
    override fun onDestroy() { worker.shutdownNow(); super.onDestroy() }

    override fun onCreate(state: Bundle?) {
        super.onCreate(state)
        System.loadLibrary("clearlink_lab")
        val ok = policyTest()
        screen = SurfaceView(this)
        setContent {
            MaterialTheme {
                Surface(Modifier.fillMaxSize()) {
                    Column(Modifier.safeDrawingPadding().verticalScroll(rememberScrollState()).padding(24.dp),
                           verticalArrangement = Arrangement.spacedBy(18.dp)) {
                        Text("清联   /   0.3 LAB", style = MaterialTheme.typography.headlineMedium)
                        Text("我的设备    Android · arm64\n严格直连    离线实验 · 未联网")
                        Text(if (ok) "本机授权与撤权自检通过" else "自检失败，已禁用播放")
                        AndroidView({ screen }, Modifier.fillMaxWidth().aspectRatio(16f/9))
                        Text(status)
                        Button(onClick = {
                            val id = generation.incrementAndGet()
                            status = "正在解码 720p30"
                            worker.execute { preview(id) }
                        }, enabled = ok && status != "正在解码 720p30") { Text("允许本次测试播放") }
                        OutlinedButton(onClick = { stopPreview() }) { Text("停止") }
                        Text("配对身份与传输绑定尚未验收。远控、音频、文件与剪贴板均未启用。")
                    }
                }
            }
        }
    }

    private fun preview(id: Long) {
        val source = MediaExtractor()
        var decoder: MediaCodec? = null
        val result = try {
            resources.openRawResourceFd(R.raw.pattern).use {
                source.setDataSource(it.fileDescriptor, it.startOffset, it.length)
            }
            source.selectTrack(0)
            val format = source.getTrackFormat(0)
            val codec = MediaCodec.createDecoderByType("video/avc")
            decoder = codec
            codec.configure(format, screen.holder.surface, null, 0)
            codec.start()
            val info = MediaCodec.BufferInfo()
            var eos = false
            var count = 0
            val start = System.nanoTime()
            while (id == generation.get() && System.nanoTime()-start < 8000000000L) {
                val input = if (eos) -1 else codec.dequeueInputBuffer(5000)
                if (input >= 0) {
                    val n = source.readSampleData(codec.getInputBuffer(input)!!, 0)
                    eos = n < 0
                    codec.queueInputBuffer(input, 0, maxOf(n,0), maxOf(0L,source.sampleTime),
                        if (eos) MediaCodec.BUFFER_FLAG_END_OF_STREAM else 0)
                    if (!eos) source.advance()
                }
                val out = codec.dequeueOutputBuffer(info, 5000)
                if (out >= 0) {
                    while (id == generation.get() && System.nanoTime()-start < info.presentationTimeUs*1000)
                        Thread.sleep(3)
                    val show = info.size > 0 && id == generation.get()
                    codec.releaseOutputBuffer(out, show)
                    if (show) count++
                    if (info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM != 0) break
                }
            }
            val kind = if (codec.codecInfo.isHardwareAccelerated) "硬件" else "软件或未知"
            "$kind · ${codec.name}\n提交至 Surface $count / 90 帧"
        } catch (e: Exception) { "播放失败 · ${e.javaClass.simpleName}" }
        finally { decoder?.release(); source.release() }
        runOnUiThread { if (generation.get()==id) status=result }
    }
}
