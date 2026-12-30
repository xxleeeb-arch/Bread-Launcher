using Microsoft.Web.WebView2.WinForms;
using System.Diagnostics;
using System.Text.Json;

class Probe {
 [STAThread] static int Main() {
    var form = new Form { Text="Bread • Windows probe", Width=1190, Height=756 };
    var web=new WebView2 { Dock=DockStyle.Fill,CreationProperties=new(){UserDataFolder=Path.Combine(Path.GetTempPath(),"BreadProbe")} };
    form.Controls.Add(web);
    int status=1;
    form.Shown+=async (_,_)=>{
      try {
        await web.EnsureCoreWebView2Async();
        web.WebMessageReceived+=(_,e)=>{
          var text=e.TryGetWebMessageAsString();
          Console.WriteLine(web.CoreWebView2.Environment.BrowserVersionString+" • "+text);
          if(text.StartsWith("Blood: ")||text.StartsWith("Glass: "))status=0;
          form.Close();
        };
        if(Environment.GetCommandLineArgs().Contains("--bench")){
          web.Source=new Uri(Path.Combine(AppContext.BaseDirectory,"bench.html"));return;
        }
        using var http=new HttpClient();
        var data=JsonDocument.Parse(await http.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"));
        var latest=data.RootElement.GetProperty("latest").GetProperty("release").GetString();
        var start=new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"probe-core.exe")) {
          RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetTempPath()
        };
        start.ArgumentList.Add(latest);
        start.ArgumentList.Add(Path.Combine(Environment.SystemDirectory,"whoami.exe"));
        start.ArgumentList.Add(Path.GetTempFileName());
        using var child=Process.Start(start);
        var answer=await child.StandardOutput.ReadToEndAsync();
        await child.WaitForExitAsync();
        File.Delete(start.ArgumentList[2]);
        if(child.ExitCode!=0 || answer!="Blood: "+latest) throw new Exception("IPC "+child.ExitCode);
        web.NavigateToString("<body><script>document.body.innerText="+JsonSerializer.Serialize(answer)+";chrome.webview.postMessage(document.body.innerText)</script>");
      }catch(Exception e){Console.Error.WriteLine(e);form.Close();}
    };
    Application.Run(form);
    return status;
 }
}
