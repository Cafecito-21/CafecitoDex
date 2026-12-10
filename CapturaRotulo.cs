using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

internal sealed class CapturaRotulo : IDisposable {
    const uint Cliente=1, ContenidoCompleto=2;
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr ventana,IntPtr destino,uint opciones);
    bool cerrado;
    Task<Bitmap> impresion;
    static Bitmap ImprimirCliente(IntPtr hwnd,Rectangle area,Rectangle juego){
        using(var imagen=new Bitmap(juego.Width,juego.Height,PixelFormat.Format32bppRgb)){
            using(var dibujo=Graphics.FromImage(imagen)){
                var destino=dibujo.GetHdc();
                try{if(!PrintWindow(hwnd,destino,Cliente|ContenidoCompleto))return null;}
                finally{dibujo.ReleaseHdc(destino);}
            }
            var corte=new Rectangle(new Point(area.Left-juego.Left,area.Top-juego.Top),area.Size);
            return imagen.Clone(corte,imagen.PixelFormat);
        }
    }
    internal async Task<Bitmap> LeerCliente(IntPtr hwnd,Rectangle area,Rectangle juego){
        if(cerrado||hwnd==IntPtr.Zero||!juego.Contains(area)||impresion!=null)return null;
        var tarea=Task.Run(()=>ImprimirCliente(hwnd,area,juego));
        impresion=tarea;
        if(await Task.WhenAny(tarea,Task.Delay(210))==tarea){
            impresion=null;
            var imagen=await tarea;
            if(!cerrado)return imagen;
            if(imagen!=null)imagen.Dispose();
        }else{
            LiberarImpresion(tarea);
        }
        return null;
    }
    async void LiberarImpresion(Task<Bitmap> tarea){
        try{using(var imagen=await tarea){}}
        catch(ExternalException){}
        catch(ArgumentException){}
        finally{impresion=null;}
    }

    public void Dispose(){cerrado=true;}
}
