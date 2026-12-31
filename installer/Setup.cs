using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Globalization;
[assembly:AssemblyTitle("Bread Launcher")]
[assembly:AssemblyVersion("0.1.0.0")]
[assembly:AssemblyInformationalVersion("0.1.0")]
class Setup:Form {
 readonly ProgressBar progress=new ProgressBar{Dock=DockStyle.Bottom,Height=12};
 readonly Label label=new Label{Dock=DockStyle.Fill,Padding=new Padding(20),AutoEllipsis=true};
 readonly Button button=new Button{Dock=DockStyle.Bottom,Height=55,BackColor=Color.FromArgb(255,183,75),ForeColor=Color.Black,FlatStyle=FlatStyle.Flat};
 static bool ru=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru";
 static string Tr(string r,string e){return ru?r:e;}
 static string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Bread Launcher");
 static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Bread Launcher.lnk");
 static string Extract(string root,Action<int> status){
    Directory.CreateDirectory(root);
    var stage=Path.Combine(root,"stage-"+Guid.NewGuid().ToString("N"));
    var target=Path.Combine(root,"app-"+Application.ProductVersion+"-"+DateTime.UtcNow.Ticks);
    using(var z=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload"))){
      int n=0;
      foreach(var f in z.Entries){
        string path=Path.GetFullPath(Path.Combine(stage,f.FullName));
        if(!path.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        if(f.Name!=""){Directory.CreateDirectory(Path.GetDirectoryName(path));f.ExtractToFile(path);}
        status(++n*100/z.Entries.Count);
      }
    }
    if(!File.Exists(Path.Combine(stage,"Bread.exe")))throw new InvalidDataException();
    Directory.Move(stage,target);return target;
 }
 static void Verify(string target){
    var exe=Path.Combine(target,"Bread.exe");
    if(!File.Exists(exe)||new FileInfo(exe).Length==0)throw new InvalidDataException();
    var start=new ProcessStartInfo(exe,"--verify"){WorkingDirectory=target,UseShellExecute=false,CreateNoWindow=true};
    using(var p=Process.Start(start)){
       if(!p.WaitForExit(60000)||p.ExitCode!=0)
          throw new InvalidDataException(Tr("Проверка EXE не прошла. Текущий ярлык сохранён.","EXE checks failed. The current shortcut is unchanged."));
    }
 }
 static string Previous {get{return Path.Combine(home,"previous.lnk");}}
 static string ShortcutTarget(string filename){
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    dynamic l=shell.CreateShortcut(filename);
    return (string)l.TargetPath;
 }
 static void Rollback(){
    if(!File.Exists(Previous))throw new FileNotFoundException();
    var old=Path.GetFullPath(ShortcutTarget(Previous));
    if(!old.StartsWith(Path.GetFullPath(home)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
       !Path.GetFileName(old).Equals("Bread.exe",StringComparison.OrdinalIgnoreCase)||!File.Exists(old))throw new InvalidDataException();
    // Recreate a clean shortcut without any stored arguments.
    Shortcut(Path.GetDirectoryName(old));
 }
 static void Shortcut(string target){
    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    string temp=Path.Combine(home,"start-"+Guid.NewGuid().ToString("N")+".lnk");
    dynamic l=shell.CreateShortcut(temp);l.TargetPath=Path.Combine(target,"Bread.exe");l.WorkingDirectory=target;l.Save();
    Directory.CreateDirectory(Path.GetDirectoryName(link));
    if(File.Exists(link))File.Replace(temp,link,Previous);else File.Move(temp,link);
 }
 bool running;
 public Setup(){
    Text="Bread Launcher";StartPosition=FormStartPosition.CenterScreen;
    Size=new Size(540,305);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;
    BackColor=Color.FromArgb(37,31,27);ForeColor=Color.White;Font=new Font("Segoe UI",11);
    label.Text=Tr("Установка для текущего пользователя","Install for this user")+"\n"+home;
    button.Text=Tr("Установить","Install");Controls.Add(label);Controls.Add(button);Controls.Add(progress);
    var back=new Button{Text=Tr("Вернуть предыдущую версию","Restore previous version"),Dock=DockStyle.Bottom,Height=46,BackColor=BackColor,ForeColor=ForeColor,FlatStyle=FlatStyle.Flat};
    if(File.Exists(Previous))Controls.Add(back);
    back.Click+=delegate{
       if(MessageBox.Show(Tr("Вернуть ярлык на предыдущую версию?","Restore the previous shortcut?"),Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
       try{Rollback();label.Text=Tr("Ярлык восстановлен.","Shortcut restored.");back.Enabled=false;}catch(Exception e){label.Text=e.Message;}
    };
    button.Click+=async delegate{
      running=true;button.Enabled=false;back.Enabled=false;
      try{
        var target=await Task.Run(()=>Extract(home,i=>BeginInvoke((Action)(()=>progress.Value=i))));
        await Task.Run(()=>Verify(target));
        Shortcut(target);
        label.Text=Tr("Готово. Ярлык добавлен в меню «Пуск».","Installed. Shortcut added to Start.");
        button.Text=Tr("Запустить","Launch");button.Enabled=true;
        var launch=new Button{Text=button.Text,Dock=DockStyle.Bottom,Height=55,BackColor=button.BackColor,ForeColor=Color.Black,FlatStyle=FlatStyle.Flat};
        Controls.Remove(button);Controls.Add(launch);
        launch.Click+=delegate{try{Process.Start(Path.Combine(target,"Bread.exe"));Close();}catch(Exception e){MessageBox.Show(e.Message);}};
      }catch(Exception e){label.Text=e.Message;button.Enabled=true;}
      finally{running=false;back.Enabled=true;}
    };
    FormClosing+=(_,e)=>e.Cancel=running;
 }
 [STAThread]static int Main(string[] args){
    if(args.Length==1&&args[0]=="--test"){
       try{
         home=Path.Combine(Environment.CurrentDirectory,"setup-test",Guid.NewGuid().ToString("N"));
         link=Path.Combine(home,"Start","Bread Launcher.lnk");
         var first=Extract(home,i=>{});Verify(first);Shortcut(first);
         if(ShortcutTarget(link)!=Path.Combine(first,"Bread.exe"))return 3;
         try{Verify(Path.Combine(home,"incomplete"));return 4;}catch(InvalidDataException){}
         if(ShortcutTarget(link)!=Path.Combine(first,"Bread.exe"))return 5;
         var updated=Extract(home,i=>{});Verify(updated);Shortcut(updated);
         if(ShortcutTarget(link)!=Path.Combine(updated,"Bread.exe"))return 6;
         Rollback();
         return ShortcutTarget(link)==Path.Combine(first,"Bread.exe")?0:7;
       }catch(Exception e){File.WriteAllText("setup-test.log",e.ToString());return 2;}
    }
    Application.EnableVisualStyles();Application.Run(new Setup());return 0;
 }
}
