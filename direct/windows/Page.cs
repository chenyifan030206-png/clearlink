using System;
using System.IO;
using System.Reflection;
using Microsoft.Web.WebView2.Core;
namespace ClearLink {
static class Page {
    public static void Open(CoreWebView2 core,CoreWebView2Environment env) {
        const string url="https://clearlink.invalid/";
        byte[] data;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("live.html"))
        using(var m=new MemoryStream()){s.CopyTo(m);data=m.ToArray();}
        core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        core.WebResourceRequested+=(s,e)=>{
            bool home=e.Request.Uri==url && e.ResourceContext==CoreWebView2WebResourceContext.Document;
            e.Response=env.CreateWebResourceResponse(new MemoryStream(home?data:new byte[0]),
                home?200:403,home?"OK":"Forbidden","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
        };
        core.NavigationStarting+=(s,e)=>{if(e.Uri!=url)e.Cancel=true;};
        core.Navigate(url);
    }
}
}
