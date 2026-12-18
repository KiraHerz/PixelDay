using System;
using System.IO;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using System.Security.Principal;

[assembly: AssemblyTitle("PixelDay — Мои дела")]
[assembly: AssemblyDescription("Пиксельный список дел для рабочего стола Windows")]
[assembly: AssemblyProduct("PixelDay")]
[assembly: AssemblyVersion("1.3.0.0")]
namespace PixelDay {
internal static class Program {
    [STAThread] public static void Main(string[] args){
        try{
            bool enable=Array.IndexOf(args,"--startup")!=-1;
            var id=@"Local\PixelDay.2b3ad19e."+WindowsIdentity.GetCurrent().User.Value;
            bool owner;
            using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,id,out owner)){
                if(!owner){signal.Set();return;}
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PixelDay","tasks.xml");
                var data=Planner.Load(file);
                var window=new Widget(data,file,DateTime.Today);
                app.MainWindow=window;
                var wait=ThreadPool.RegisterWaitForSingleObject(signal,(state,timeout)=>{
                    window.Dispatcher.BeginInvoke(new Action(window.Unfold));
                },null,Timeout.Infinite,false);
                if(enable) {
                    try{Startup.Set(true);}
                    catch(Exception ex){MessageBox.Show("Не удалось включить автозапуск.\n"+ex.Message,window.Title,MessageBoxButton.OK,MessageBoxImage.Warning);}
                }
                app.Run(window);wait.Unregister(null);
            }
        }catch(Exception e){
            MessageBox.Show(e.Message+"\n"+e.GetBaseException().Message,"PixelDay — Ошибка запуска",MessageBoxButton.OK,MessageBoxImage.Warning);
        }
    }
}
}


