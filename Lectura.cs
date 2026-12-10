using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

internal static class Lectura {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr contexto);
    internal static void ConfigurarMonitores(){
        try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return;}
        catch(EntryPointNotFoundException){}
        SetProcessDPIAware();
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point punto);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr ventana,uint tipo);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out Rect rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd,ref Point point);
[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder s,int n);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr proc,int flags,System.Text.StringBuilder s,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    static IntPtr vinculo;static uint propietario;
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint milisegundos);
    static IntPtr esperaCliente;
    static uint clienteObservado;
    internal static bool ClienteCerrado {
        get { return esperaCliente!=IntPtr.Zero&&WaitForSingleObject(esperaCliente,0)==0; }
    }
    internal static void DejarDeEsperarCliente(){
        if(esperaCliente!=IntPtr.Zero)CloseHandle(esperaCliente);
        esperaCliente=IntPtr.Zero;clienteObservado=0;
    }
    static void ObservarCliente(uint pid){
        if(clienteObservado==pid&&esperaCliente!=IntPtr.Zero)return;
        DejarDeEsperarCliente();
        // SYNCHRONIZE: solo vigila que termine el proceso, sin acceso a su memoria.
        esperaCliente=OpenProcess(0x00100000,false,pid);
        clienteObservado=pid;
    }
    static void RegistrarCliente(IntPtr h,uint pid){
        vinculo=h;propietario=pid;ObservarCliente(pid);
    }
    internal static bool ClienteEnTransicion {get;private set;}
    internal static IntPtr VentanaJuego {
        get{return vinculo==GetForegroundWindow()?vinculo:IntPtr.Zero;}
    }
    internal static bool RotuloTapado(Rectangle hud){
        var juego=VentanaJuego;
        if(juego==IntPtr.Zero)return false;
        int y=hud.Top+Math.Min(18,hud.Height/2);
        return PuntoTapado(juego,new Point(hud.Left+Math.Min(40,hud.Width/4),y))||
            PuntoTapado(juego,new Point(hud.Left+Math.Min(145,hud.Width/2),y));
    }
    static bool PuntoTapado(IntPtr juego,Point punto){
        var visible=WindowFromPoint(punto);
        return visible!=IntPtr.Zero&&visible!=juego&&GetAncestor(visible,2)!=juego;
    }
    internal static bool MarcoDeRivalTapado(Rectangle marco){
        var juego=VentanaJuego;
        if(juego==IntPtr.Zero||marco.Width<12)return false;
        int tapados=0;
        foreach(int pos in new[]{1,2,3})
            if(PuntoTapado(juego,new Point(marco.Left+marco.Width*pos/4,marco.Top-4)))tapados++;
        return tapados>=2;
    }
    internal static bool ZonaDeRivalesTapada(Rectangle areaJuego){
        var juego=VentanaJuego;
        if(juego==IntPtr.Zero)return false;
        // Comprueba los inicios de las barras y los nombres. Una ventana en el extremo
        // derecho puede cubrir solo el final de dos barras, dejando visible su PS.
        foreach(double columna in new[]{.18,.25,.32,.43,.50,.61,.69}){
            foreach(double fila in new[]{.108,.132,.169,.192}){
                if(PuntoTapado(juego,new Point(areaJuego.Left+(int)(areaJuego.Width*columna),
                    areaJuego.Top+(int)(areaJuego.Height*fila))))return true;
            }
        }
        return false;
    }
    static string Imagen(uint pid){
        var handle=OpenProcess(0x1000,false,pid);if(handle==IntPtr.Zero)return "";
        try{var s=new System.Text.StringBuilder(1024);int n=s.Capacity;return QueryFullProcessImageName(handle,0,s,ref n)?s.ToString():"";}finally{CloseHandle(handle);}
    }
    internal static bool EsCliente(string path,string titulo,string clase){
        string nombre=Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        bool render=clase.StartsWith("GLFW",StringComparison.OrdinalIgnoreCase)||clase.StartsWith("LWJGL",StringComparison.OrdinalIgnoreCase);
        bool java=nombre=="java"||nombre=="javaw";
        return nombre=="pokemmo"||nombre=="pokemmo-debug"||
            (java&&(path.IndexOf(@"\PokeMMO\",StringComparison.OrdinalIgnoreCase)>=0||titulo.StartsWith("PokeMMO",StringComparison.OrdinalIgnoreCase)))||
            (render&&titulo.StartsWith("PokeMMO",StringComparison.OrdinalIgnoreCase));
    }
    static bool Identidad(IntPtr h,uint pid,bool manual){
        var t=new System.Text.StringBuilder(256);GetWindowText(h,t,t.Capacity);
        var c=new System.Text.StringBuilder(128);GetClassName(h,c,c.Capacity);
        string path=Imagen(pid);
        if(EsCliente(path,t.ToString(),c.ToString()))return true;
        return manual&&(c.ToString().StartsWith("GLFW")||c.ToString().StartsWith("LWJGL"))&&t.ToString().IndexOf("MMO",StringComparison.OrdinalIgnoreCase)>=0;
    }
    internal static bool Vincular(){
        IntPtr h=GetForegroundWindow();uint pid;GetWindowThreadProcessId(h,out pid);
        if(!Identidad(h,pid,true))return false;RegistrarCliente(h,pid);return true;
    }
    internal static Rectangle AreaJuego(){
        ClienteEnTransicion=false;
        IntPtr h=GetForegroundWindow();
        if(h==IntPtr.Zero){
            ClienteEnTransicion=vinculo!=IntPtr.Zero&&IsWindow(vinculo)&&!IsIconic(vinculo);
            return Rectangle.Empty;
        }
        uint pid;GetWindowThreadProcessId(h,out pid);
        if(pid==0)return Rectangle.Empty;
        if(h!=vinculo||pid!=propietario){if(!Identidad(h,pid,false))return Rectangle.Empty;RegistrarCliente(h,pid);}
        if(IsIconic(h))return Rectangle.Empty;
        Rect r;var p=Point.Empty;
        if(!GetClientRect(h,out r)||!ClientToScreen(h,ref p)||r.Right<64||r.Bottom<64){
            ClienteEnTransicion=IsWindow(h);
            return Rectangle.Empty;
        }
        return new Rectangle(p,new Size(r.Right-r.Left,r.Bottom-r.Top));
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr handle,System.Text.StringBuilder title,int max);

    internal static Bitmap Captura(Rectangle area) {
        if(area.Width<1||area.Height<1||!SystemInformation.VirtualScreen.Contains(area))
            throw new System.ComponentModel.Win32Exception(87,"La zona de lectura está fuera de la pantalla.");
        var b = new Bitmap(area.Width, area.Height);
        try { using (var g = Graphics.FromImage(b)) g.CopyFromScreen(area.Location, Point.Empty, area.Size); return b; }
        catch { b.Dispose(); throw; }
    }
    internal static double? Salud(Bitmap b) {
        int relleno = 0;
        for (int x=0; x<b.Width; x++) {
            Color c = b.GetPixel(x,b.Height/2);
            bool verde = c.G > 65 && c.G > c.R*1.13 && c.G > c.B*1.18;
            bool amarilloRojo = c.R > 90 && c.R > c.B*1.6 && c.G < c.R*1.15;
            if (!(verde || amarilloRojo)) break;
            relleno++;
        }
        if (relleno == 0) return null;
        return 100.0 * relleno / b.Width;
    }
    static OcrEngine motor;
    internal sealed class OcrNoDisponible : InvalidOperationException {
        internal OcrNoDisponible():base("Instala el reconocimiento de texto en la configuración de idioma de Windows."){}
    }
    internal static Size TamanoOcr(Size origen,int escala,int maximo){
        double factor=Math.Min(escala,maximo/(double)Math.Max(origen.Width,origen.Height));
        return new Size(Math.Max(1,(int)(origen.Width*factor)),Math.Max(1,(int)(origen.Height*factor)));
    }
    internal static async Task<string> TextoClaro(Bitmap imagen,int umbral=180){
        using(var contraste=new Bitmap(imagen.Width,imagen.Height)){
            for(int y=0;y<imagen.Height;y++){
                for(int x=0;x<imagen.Width;x++){
                    var c=imagen.GetPixel(x,y);
                    int minimo=Math.Min(c.R,Math.Min(c.G,c.B));
                    int maximo=Math.Max(c.R,Math.Max(c.G,c.B));
                    contraste.SetPixel(x,y,minimo>=umbral&&maximo-minimo<=45?Color.Black:Color.White);
                }
            }
            return await Texto(contraste,3);
        }
    }
    internal static async Task<string> Texto(Bitmap b, int escala=2, bool chat=false,Action<OcrResult,double,double> observar=null) {
        if(motor==null){
            motor=OcrEngine.TryCreateFromUserProfileLanguages();
            if(motor==null)
                foreach(var idioma in OcrEngine.AvailableRecognizerLanguages){
                    motor=OcrEngine.TryCreateFromLanguage(idioma);
                    if(motor!=null)break;
                }
        }
        if(motor==null)throw new OcrNoDisponible();
        Size tamano=TamanoOcr(b.Size,escala,(int)OcrEngine.MaxImageDimension);
        int ancho=tamano.Width,alto=tamano.Height;
        using(var zoom=new Bitmap(ancho,alto,PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(zoom)){
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.DrawImage(b,0,0,ancho,alto);
            }
            var datos=zoom.LockBits(new Rectangle(0,0,ancho,alto),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            var bytes=new byte[ancho*alto*4];
            try{
                for(int y=0;y<alto;y++)Marshal.Copy(IntPtr.Add(datos.Scan0,y*datos.Stride),bytes,y*ancho*4,ancho*4);
            }finally{zoom.UnlockBits(datos);}
            if(chat){
                for(int i=0;i<bytes.Length;i+=4){
                    int luz=(bytes[i]*2+bytes[i+1]*5+bytes[i+2]*3)/10;
                    byte tono=(byte)(luz>88?0:255);
                    bytes[i]=bytes[i+1]=bytes[i+2]=tono;
                }
            }
            using(var pixels=SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(),BitmapPixelFormat.Bgra8,ancho,alto,BitmapAlphaMode.Ignore)){
                var result=await motor.RecognizeAsync(pixels);
                if(observar!=null)observar(result,b.Width/(double)ancho,b.Height/(double)alto);
                return string.Join("\n",System.Linq.Enumerable.Select(result.Lines,linea=>linea.Text));
            }
        }
    }
    internal static int FilaDeBarra(Bitmap imagen){
        int muestras=0;
        for(int x=8;x<imagen.Width-8;x+=4)muestras++;
        int salto=Math.Max(1,imagen.Height/15);
        for(int y=2;y<imagen.Height-3*salto;y++){
            int coincide=0;
            for(int x=8;x<imagen.Width-8;x+=4){
                Color claro=imagen.GetPixel(x,y), oscuro=imagen.GetPixel(x,y+3*salto);
                if(claro.R>165&&Math.Abs(claro.R-claro.G)<24&&Math.Abs(claro.R-claro.B)<24&&
                    oscuro.R<82&&Math.Abs(oscuro.R-oscuro.B)<30)coincide++;
            }
            if(coincide>=muestras*.83&&muestras>0)return y;
        }
        return -1;
    }
    internal static double? SaludEnHUD(Bitmap imagen,int filaBarra=-1){
        int mejor=0;
        int escala=Math.Max(1,imagen.Height/21);
        int inicioFila=filaBarra<0?0:Math.Max(0,filaBarra-8*escala);
        int finFila=filaBarra<0?imagen.Height:Math.Max(inicioFila,filaBarra-escala);
        for(int y=inicioFila;y<finFila;y++){
            int x=0;
            // Admite el borde de la barra y desplazamientos pequeños del HUD.
            int margen=Math.Min(imagen.Width,Math.Max(2,imagen.Width/35));
            while(x<margen&&!ColorDePS(imagen.GetPixel(x,y),filaBarra>=0))x++;
            if(x==margen)continue;
            int inicio=x;
            while(x<imagen.Width&&ColorDePS(imagen.GetPixel(x,y),filaBarra>=0))x++;
            mejor=Math.Max(mejor,x-inicio);
        }
        if(mejor==0)return null;
        return mejor>=imagen.Width-2?100:100.0*mejor/imagen.Width;
    }
    internal static double? SaludEnMarcoOscuro(Bitmap imagen){
        int fila;
        return BuscarMarcoOscuro(imagen,out fila);
    }
    internal static double? BuscarMarcoOscuro(Bitmap imagen,out int filaRelleno){
        filaRelleno=-1;
        int alto=Math.Max(1,imagen.Width/215);
        int minimo=imagen.Width*3/4, mejor=0;
        // El tema oscuro encierra el relleno con dos líneas negras continuas.
        for(int y=alto;y+12*alto<imagen.Height;y++){
            int borde=0, separacion=0;
            for(int x=5;x<imagen.Width-3;x+=2){
                var arriba=imagen.GetPixel(x,y);
                var abajo=imagen.GetPixel(x,y+12*alto);
                if(Math.Max(arriba.R,Math.Max(arriba.G,arriba.B))<26&&
                   Math.Max(abajo.R,Math.Max(abajo.G,abajo.B))<34)borde+=2;
                var centro=imagen.GetPixel(x,y+5*alto);
                if(Math.Max(centro.R,Math.Max(centro.G,centro.B))>=45)separacion+=2;
            }
            if(borde<minimo||separacion==0)continue;
            for(int fila=y+2*alto;fila<y+9*alto;fila++){
                int x=0,margen=Math.Max(6,imagen.Width/22);
                while(x<margen&&!ColorDePS(imagen.GetPixel(x,fila),true))x++;
                if(x==margen)continue;
                int inicio=x;
                while(x<imagen.Width&&ColorDePS(imagen.GetPixel(x,fila),true))x++;
                if(x-inicio>mejor){mejor=x-inicio;filaRelleno=fila;}
            }
        }
        return mejor==0?(double?)null:mejor>=imagen.Width-5?100:100.0*mejor/imagen.Width;
    }
    internal static bool ColorDePS(Color c,bool barraConfirmada){
        return c.G>65&&c.G>c.R*1.13&&c.G>c.B*1.18||
            c.R>90&&c.R>c.B*(barraConfirmada?1.25:1.6)&&c.G<c.R*1.15&&
            (!barraConfirmada||c.R-c.B>=30);
    }
}
internal sealed class Selector : Form {
    Point inicio;
    bool arrastre;
    internal Rectangle Zona;
    public Selector(string ayuda) {
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
        Bounds=SystemInformation.VirtualScreen; TopMost=true; ShowInTaskbar=false;
        BackColor=Color.Black; Opacity=0.38; Cursor=Cursors.Cross; DoubleBuffered=true;
        var etiqueta=new Label {Text=ayuda+"   ·   Esc para cancelar",AutoSize=true,ForeColor=Color.White,Font=new Font("Segoe UI",16)};
        var monitor=Screen.FromPoint(Cursor.Position).Bounds;
        etiqueta.Location=new Point(monitor.Left-Bounds.Left+16,monitor.Top-Bounds.Top+10); Controls.Add(etiqueta);
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) DialogResult=DialogResult.Cancel;};
        MouseDown+=(s,e)=>{inicio=e.Location;arrastre=true;Capture=true;};
        MouseMove+=(s,e)=>{if(arrastre){Zona=Rectangle.FromLTRB(Math.Min(inicio.X,e.X),Math.Min(inicio.Y,e.Y),Math.Max(inicio.X,e.X),Math.Max(inicio.Y,e.Y));Invalidate();}};
        Paint+=(s,e)=>{using(var p=new Pen(Color.Lime,2))e.Graphics.DrawRectangle(p,Zona);};
        MouseUp+=(s,e)=>{if(!arrastre)return;arrastre=false;Capture=false;if(Zona.Width<8||Zona.Height<2)return;Zona=RectangleToScreen(Zona);DialogResult=DialogResult.OK;};
    }
}
