import java.io.File;
import javax.imageio.ImageIO;
import cn.clearlink.direct.Setup;
import com.google.zxing.*;
import com.google.zxing.common.HybridBinarizer;
import com.google.zxing.qrcode.QRCodeReader;

class ScanCheck {
    public static void main(String[] args) throws Exception {
        var image=ImageIO.read(new File(args[0]));
        int w=image.getWidth(), h=image.getHeight();
        var y=new byte[w*h];
        for(int i=0;i<y.length;i++)y[i]=(byte)image.getRGB(i%w,i/w);
        var source=new PlanarYUVLuminanceSource(y,w,h,0,0,w,h,false);
        var raw=new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(source))).getText();
        var setup=Setup.Companion.parse(raw);
        if(!setup.getMode().equals("T")||!setup.getIp().equals("100.111.22.33")||
            !setup.getPin().equals("0123456789ABCDEF0123456789ABCDEF"))throw new AssertionError();
        for(String s:new String[]{raw+"|extra",raw.replace("100.","192."),raw.replace("|T|","|L|"),
            raw.replace("100.","127."),raw.replace("ABC","ZZZ"),"https://example.org"})
            if(Setup.Companion.parse(s)!=null)throw new AssertionError();
        System.out.println("PASS Windows QR to Android decoder and parser, invalid data refused");
    }
}
