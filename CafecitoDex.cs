using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed partial class Dex : Form {
        readonly NumericUpDown perfil=Numero(1,99,1);
    readonly CheckBox faltan=new CheckBox {Text="Solo los que me faltan",AutoSize=true};
    string ClavePerfil {get {return @"Software\CafecitoDex\Perfil"+perfil.Value;}}
    readonly TabControl tabs=new TabControl { Dock=DockStyle.Fill };
    readonly FlowLayoutPanel batalla=Pagina(), mapa=Pagina();
    readonly ComboBox especie=Combo(), estado=Combo(), region=Combo(), ruta=Combo();
    readonly ComboBox entornoCaptura=Combo();
    readonly NumericUpDown tasa=Numero(1,255,35), hp=Numero(0,100,100), turno=Numero(1,100,1);
    readonly CheckBox noche=new CheckBox {Text="Noche o cueva",AutoSize=true};
    readonly CheckBox auto=new CheckBox {Text="Leer el combate",AutoSize=true}, gps=new CheckBox {Text="Leer la ruta",AutoSize=true};
    readonly Label resultado=Nota(""), aviso=Nota("Modo manual"), ubicacion=Nota("Selecciona tu región y ruta.");
    readonly DataGridView tabla=new DataGridView {ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.AllCells,Height=285,Width=495,BackgroundColor=Color.White};
    readonly Dictionary<string,int> tasas=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,string> nombresCombate;
    readonly Dictionary<string,bool> tiposMalla=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
    readonly string[][] registros;
    readonly Dictionary<string,string[][]> catalogoPorZona;
    readonly Dictionary<string,Rectangle> zonas=new Dictionary<string,Rectangle>();
    readonly PanelJuego panel=new PanelJuego();
    readonly NotifyIcon bandeja=new NotifyIcon();
    ToolStripMenuItem salirDex;
    ContextMenuStrip menuIdiomas;
    bool cerrandoDex;
    readonly ComboBox colores=Combo();
    
    const string Preferencias=@"Software\CafecitoDex\Panel";
    static object LeerPreferencia(string clave,object defecto){
        try{using(var k=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Preferencias,false))return k==null?defecto:k.GetValue(clave,defecto);}
        catch(System.Security.SecurityException){return defecto;}catch(UnauthorizedAccessException){return defecto;}
    }
    static void GuardarPreferencia(string clave,object valor){
        try{using(var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Preferencias))k.SetValue(clave,valor);}
        catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}
    }
    Func<Rectangle> ObtenerAreaJuego=Lectura.AreaJuego;
    Func<bool> ClienteEnTransicion=()=>Lectura.ClienteEnTransicion;
    DateTime ventanaInciertaDesde,capturaInciertaDesde,lecturaInciertaDesde;
    Func<Rectangle,Bitmap> CapturarArea=Lectura.Captura;
    readonly Timer reloj=new Timer {Interval=225};
    bool valido, ocupado;
    int revision;
    DateTime reintentarLectura,proximaUbicacionEnCombate;
    Rectangle lectorEnJuego;
    IntPtr ultimaVentanaJuego;
    static FlowLayoutPanel Pagina(){return new FlowLayoutPanel {Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(10)};}
    static ComboBox Combo(){return new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Width=182};}
    static NumericUpDown Numero(int min,int max,int value){return new NumericUpDown {Minimum=min,Maximum=max,Value=value,Width=65};}
    static Label Nota(string s){return new Label {Text=s,AutoSize=true,MaximumSize=new Size(485,0),Margin=new Padding(4,5,4,5)};}
    static void Fila(FlowLayoutPanel p,params Control[] controles){
        var f=new FlowLayoutPanel {AutoSize=true,WrapContents=false,Margin=new Padding(0,2,0,2)};
        f.Controls.AddRange(controles);p.Controls.Add(f);
    }
    static Button Boton(string s,Action accion){var b=new Button {Text=s,AutoSize=true};b.Click+=(o,e)=>accion();return b;}
    static double Chance(double salud,double baseRate,double ball,double status){
        return Math.Min(100,100*(1-2*salud/300)*baseRate*ball*status/255);
    }
    static string[][] LeerTabla(string carpeta,string archivo,int columnas){
        var filas=File.ReadLines(Path.Combine(carpeta,archivo),Encoding.UTF8)
            .Where(l=>!string.IsNullOrWhiteSpace(l)).Select(l=>l.Split('\t')).ToArray();
        if(filas.Length==0||filas.Any(f=>f.Length!=columnas||string.IsNullOrWhiteSpace(f[0])))
            throw new InvalidDataException(archivo+" está incompleto o dañado. Extrae una copia nueva del ZIP.");
        return filas;
    }
    public Dex(){
        Text="Cafecito Chill · Ajustes de Cafecito Dex"; Font=new Font("Segoe UI",9.5f);ClientSize=new Size(555,535);MinimumSize=new Size(530,420);TopMost=true;
        int guardadoIdioma;
        int.TryParse(Convert.ToString(LeerPreferencia("Idioma154",0)),out guardadoIdioma);
        Idioma.Actual=Environment.GetCommandLineArgs().Any(arg=>arg.StartsWith("--",StringComparison.Ordinal))?0:Math.Max(0,Math.Min(2,guardadoIdioma));
        var dir=AppDomain.CurrentDomain.BaseDirectory;
        foreach(var archivo in new[]{"especies.tsv","rutas.tsv","tipos.tsv","ubicaciones.tsv","subzonas.tsv","hordas-ev.tsv","idiomas.tsv"})
            if(!File.Exists(Path.Combine(dir,archivo)))
                throw new FileNotFoundException("Falta "+archivo+". Extrae todos los archivos del ZIP en una misma carpeta y abre CafecitoDex.exe desde allí.");
        foreach(var c in LeerTabla(dir,"especies.tsv",2)){
            int valor;
            if(!int.TryParse(c[1],out valor)||valor<1||valor>255||tasas.ContainsKey(c[0]))
                throw new InvalidDataException("especies.tsv contiene una tasa inválida. Extrae una copia nueva del ZIP.");
            tasas.Add(c[0],valor);
        }
        registros=LeerTabla(dir,"rutas.tsv",9);
        catalogoPorZona=registros.GroupBy(f=>f[0]+"|"+f[1]).ToDictionary(g=>g.Key,g=>g.ToArray());
        foreach(var sub in Subzonas){var clave=sub[0]+"|"+sub[3];if(!catalogoPorZona.ContainsKey(clave))catalogoPorZona.Add(clave,new string[0][]);}
        foreach(var campos in LeerTabla(dir,"tipos.tsv",2)){
            tiposMalla[campos[0]]=campos[1]=="1";
        }
        nombresCombate=tasas.Keys.Concat(registros.Select(f=>f[2])).GroupBy(Normalizar)
            .ToDictionary(g=>g.Key,g=>g.First());
        var a=new TabPage("Captura");a.Controls.Add(batalla);tabs.TabPages.Add(a);
        var b=new TabPage("Pokémon por ruta");b.Controls.Add(mapa);tabs.TabPages.Add(b);Controls.Add(tabs);
        batalla.Controls.Add(Nota("Probabilidad estimada por lanzamiento · Encuentro salvaje individual"));
        especie.Items.Add("Tasa personalizada");especie.Items.AddRange(tasas.Keys.OrderBy(x=>x).ToArray());
        especie.SelectedItem="Ditto";estado.Items.AddRange(new[]{"Sin estado","Dormido / congelado","Paralizado / quemado / envenenado"});estado.Width=240;estado.SelectedIndex=0;
        Fila(batalla,Nota("Especie"),especie,Nota("Tasa base"),tasa);
        Fila(batalla,Nota("PS %"),hp,Nota("Turno"),turno,noche);
        Fila(batalla,Nota("Estado"),estado);
        entornoCaptura.Items.AddRange(new[]{"Automático","Tierra","Surf o bajo el agua","Pesca"});
        entornoCaptura.SelectedIndex=0;
        Fila(batalla,Nota("Entorno"),entornoCaptura);
        Fila(batalla,auto);
        batalla.Controls.Add(aviso);resultado.Font=new Font("Segoe UI",12);batalla.Controls.Add(resultado);
        batalla.Controls.Add(Nota("Estado, turno y noche/cueva se indican a mano. Las reglas especiales de evento, alfa, incursión y Safari quedan fuera de este cálculo."));
        region.Items.AddRange(registros.Select(r=>r[0]).Distinct().ToArray());
        region.Enabled=false;
        Fila(mapa,Nota("Región detectada"),region,Nota("Ruta"),ruta);ruta.Width=150;
        Fila(mapa,gps);
                Fila(mapa,Nota("Perfil"),perfil,faltan,Boton("Marcar / desmarcar",Marcar));
        tabla.SelectionMode=DataGridViewSelectionMode.FullRowSelect;tabla.MultiSelect=false;
        perfil.ValueChanged+=(s,e)=>MostrarRuta();faltan.CheckedChanged+=(s,e)=>MostrarRuta();
        mapa.Controls.Add(ubicacion);mapa.Controls.Add(tabla);
        foreach(var c in new[]{"Pokémon","Método","Nivel","Mañana","Día","Noche","Estación"})tabla.Columns.Add(c,c);
        mapa.Controls.Add(Nota("Las columnas de hora indican aparición. Desliza la tabla para ver la estación. Fuente del catálogo inicial: MMOBreeder."));
        region.SelectedIndexChanged+=(s,e)=>{revision++;ruta.Items.Clear();ruta.Items.AddRange(registros.Where(x=>x[0]==region.Text).Select(x=>x[1]).Distinct().OrderBy(x=>{int n;return int.TryParse(x,out n)?n:int.MaxValue;}).ToArray());ruta.SelectedIndex=ruta.Items.Count==0?-1:0;};
        ruta.SelectedIndexChanged+=(s,e)=>MostrarRuta();
        especie.SelectedIndexChanged+=(s,e)=>{int v;if(tasas.TryGetValue(especie.Text,out v))tasa.Value=v;Actualizar();};
        tasa.ValueChanged+=(s,e)=>Actualizar();hp.DecimalPlaces=1;hp.ValueChanged+=(s,e)=>Actualizar();turno.ValueChanged+=(s,e)=>Actualizar();
        estado.SelectedIndexChanged+=(s,e)=>Actualizar();noche.CheckedChanged+=(s,e)=>Actualizar();
        entornoCaptura.SelectedIndexChanged+=(s,e)=>{Actualizar();if(valido&&rivalActivo!=null)RenderizarCaptura();};
        auto.CheckedChanged+=(s,e)=>{revision++;valido=false;

            especie.Enabled=hp.Enabled=!auto.Checked;tasa.Enabled=!auto.Checked && especie.SelectedIndex==0;
            aviso.Text=auto.Checked?"Esperando el juego…":"Modo manual";Actualizar();};
        gps.CheckedChanged+=(s,e)=>{revision++;
            
            ruta.Enabled=!gps.Checked;MostrarRuta();};
        tabs.SelectedIndexChanged+=(s,e)=>{revision++;valido=false;Actualizar();};
        Actualizar();PrepararPanel();
        auto.Checked=true;
        gps.Checked=true;
        tabs.SelectedIndex=1;
        reloj.Tick+=async(s,e)=>{
            if(Lectura.ClienteCerrado){Close();return;}
            if(ocupado)return;
            ocupado=true;
            try{
                await Leer();
                if(DateTime.UtcNow>=reintentarLectura)lecturaInciertaDesde=DateTime.MinValue;
                if(DateTime.UtcNow>=reintentarLectura)capturaInciertaDesde=DateTime.MinValue;
                if(!IsDisposed&&avisosVisibles.Checked&&DateTime.UtcNow>=proximaLecturaAvisos)
                    await LeerAvisosVisibles(ObtenerAreaJuego());
            }catch(Exception error){RecuperarLectura(error);}
            finally{ocupado=false;}
        };
        reloj.Start();
        FormClosing+=(s,e)=>{
            cerrandoDex=true;revision++;
            reloj.Stop();relojAvisos.Stop();Lectura.DejarDeEsperarCliente();CerrarRed();
            sonidoAviso.Stop();
            panel.Hide();bandeja.Visible=false;
        };
        FormClosed+=(s,e)=>{reloj.Dispose();bandeja.Dispose();panel.Dispose();};
    }
    void RecuperarLectura(Exception error){
        if(IsDisposed||panel.IsDisposed)return;
        string mensaje;
        if(error is Lectura.OcrNoDisponible){
            mensaje="Activa el reconocimiento de texto en Idioma de Windows.";
            reintentarLectura=DateTime.UtcNow.AddSeconds(3);
        }else if(error is System.ComponentModel.Win32Exception||error is System.Runtime.InteropServices.ExternalException){
            mensaje="Volviendo a leer la ventana de PokéMMO.";
            var ahora=DateTime.UtcNow;
            reintentarLectura=ahora.AddMilliseconds(250);
            if(capturaInciertaDesde==DateTime.MinValue)capturaInciertaDesde=ahora;
            var juego=ObtenerAreaJuego();
            if(juego.IsEmpty&&!ClienteEnTransicion()){panel.Hide();return;}
            if(panel.Visible&&ahora-capturaInciertaDesde<TimeSpan.FromMilliseconds(950))return;
        }else{
            mensaje="Volviendo a leer la ubicación.";
            var ahora=DateTime.UtcNow;
            if(lecturaInciertaDesde==DateTime.MinValue)lecturaInciertaDesde=ahora;
            reintentarLectura=ahora.AddMilliseconds(400);
            if(panel.Visible&&ahora-lecturaInciertaDesde<TimeSpan.FromMilliseconds(2500))return;
        }
        LimpiarCombate();
        valido=false;
        panel.Datos("Lectura en pausa","PokéMMO",new string[0][],mensaje);
        aviso.Text=mensaje;
        Actualizar();
    }
        void Marcar(){
        if(tabla.CurrentRow==null)return;
        string nombre=(string)tabla.CurrentRow.Cells[0].Value;
        using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ClavePerfil)){
            if(key.GetValue(nombre)==null)key.SetValue(nombre,1);else key.DeleteValue(nombre,false);
        }
        MostrarRuta();
    }
    void MostrarRuta(){
                tabla.Rows.Clear();
        using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ClavePerfil)){
            foreach(var x in registros.Where(x=>x[0]==region.Text&&x[1]==ruta.Text)){
                bool capturado=key!=null&&key.GetValue(x[2])!=null;
                if(faltan.Checked&&capturado)continue;
                int index=tabla.Rows.Add(x.Skip(2).ToArray());
                if(capturado)tabla.Rows[index].Cells[0].Style.ForeColor=Color.SeaGreen;
            }
        }
        ubicacion.Text=region.Text+" · "+(Regex.IsMatch(ruta.Text,@"^\d+$")?"Ruta ":"")+ruta.Text+" · "+tabla.Rows.Count+" condiciones de encuentro";
    }
    void PrepararPanel(){
        var opciones=Pagina();var tab=new TabPage("Apariencia y créditos");tab.Controls.Add(opciones);tabs.TabPages.Add(tab);
        colores.Items.AddRange(PanelJuego.Temas);
        int guardado;int.TryParse(Convert.ToString(LeerPreferencia("Tema03",0)),out guardado);
        colores.SelectedIndex=Math.Max(0,Math.Min(colores.Items.Count-1,guardado));panel.Tema(colores.SelectedIndex);
        colores.SelectedIndexChanged+=(s,e)=>{panel.Tema(colores.SelectedIndex);GuardarPreferencia("Tema03",colores.SelectedIndex);};
        panel.HordasPrimero=Convert.ToString(LeerPreferencia("HordasPrimero",0))=="1";
        panel.CambiarSenuelo=()=>{
            var ahora=DateTime.UtcNow;
            PintarZona(lecturaZona.Ciudad,lecturaZona.Numero,lecturaZona.Hora,lecturaZona.Estacion,"",lecturaZona.Pendiente(ahora));
        };
        panel.Reiniciar=ReiniciarLectura;
        panel.CambiarHordas=valor=>{
            GuardarPreferencia("HordasPrimero",valor?1:0);
            panel.CambiarSenuelo();
        };
        var idioma=Combo();
        idioma.Items.AddRange(new[]{"Español","English","Português"});
        idioma.SelectedIndex=Idioma.Actual;
        idioma.SelectedIndexChanged+=(s,e)=>{
            Idioma.Actual=idioma.SelectedIndex;
            GuardarPreferencia("Idioma154",Idioma.Actual);
            Idioma.Refrescar(this);
            Idioma.RefrescarPaneles(new[]{menuIdiomas, panel.MenuTemas});
            panel.Invalidate();
        };
        Fila(opciones,Nota("Idioma"),idioma);
        Fila(opciones,Nota("Tema de color"),colores);
        opciones.Controls.Add(Nota("Arrastra el encabezado para mover la tarjeta. Usa la flecha para contraerla y la rueda para recorrer la lista."));
        opciones.Controls.Add(Nota("Cafecito Chill · Diseño de Cafecito Dex"));
        opciones.Controls.Add(Nota("Fuentes: MMOBreeder (rutas y avisos), PokéMMO Tools / PokéMMO Hub (tasas base) y PikaMMO (avisos). Créditos y enlaces en README.md."));
        var menu=new ContextMenuStrip();menuIdiomas=menu;
        Action colorearMenu=()=>menu.Renderer=new ToolStripProfessionalRenderer(new ColoresMenu(colores.SelectedIndex)){RoundedEdges=false};
        colorearMenu();
        colores.SelectedIndexChanged+=(s,e)=>colorearMenu();
        menu.Items.Add("Abrir ajustes",null,(s,e)=>AbrirAjustes());
        menu.Items.Add("Reiniciar lectura",null,(s,e)=>ReiniciarLectura());
        var temas=new ToolStripMenuItem("Tema de color");
        for(int i=0;i<PanelJuego.Temas.Length;i++){int indice=i;temas.DropDownItems.Add(PanelJuego.Temas[i],null,(s,e)=>colores.SelectedIndex=indice);}
        menu.Items.Add(temas);
        var menuTemas=new ContextMenuStrip{ForeColor=Color.WhiteSmoke};
        for(int i=0;i<PanelJuego.Temas.Length;i++){
            int indice=i;
            menuTemas.Items.Add(PanelJuego.Temas[i],null,(s,e)=>colores.SelectedIndex=indice);
        }
        menuTemas.Opening+=(s,e)=>{
            menuTemas.Renderer=menu.Renderer;
            foreach(ToolStripMenuItem item in menuTemas.Items){
                item.ForeColor=Color.WhiteSmoke;
                item.Checked=menuTemas.Items.IndexOf(item)==colores.SelectedIndex;
            }
        };
        panel.MenuTemas=menuTemas;
        FormClosed+=(s,e)=>{menuTemas.Dispose();menu.Dispose();};


        if(!Environment.GetCommandLineArgs().Any(arg=>arg.StartsWith("--",StringComparison.Ordinal)))
            panel.CargarSpritesOriginales(Convert.ToString(LeerPreferencia("RomBalls12","")));
        string carpetaSprites=Convert.ToString(LeerPreferencia("SpritesBalls",""));
        if(carpetaSprites.Length>0)panel.CargarSpritesBalls(carpetaSprites);
        else panel.CargarSpritesBalls(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PokeMMO","dump"));
        if(!Environment.GetCommandLineArgs().Any(arg=>arg.StartsWith("--",StringComparison.Ordinal)))
            Shown+=(s,e)=>panel.CargarIconosEncuentros(consultaWeb.Checked);
        salirDex=(ToolStripMenuItem)menu.Items.Add("Salir de Cafecito Dex",null,(s,e)=>Close());
        menu.ForeColor=Color.WhiteSmoke;
        foreach(ToolStripMenuItem item in menu.Items)item.ForeColor=Color.WhiteSmoke;
        temas.DropDown.ForeColor=Color.WhiteSmoke;
        foreach(ToolStripItem item in temas.DropDownItems)item.ForeColor=Color.WhiteSmoke;
        temas.DropDownOpening+=(s,e)=>temas.DropDown.Renderer=menu.Renderer;
        bandeja.Text="Cafecito Dex · Cafecito Chill";bandeja.Icon=SystemIcons.Information;bandeja.ContextMenuStrip=menu;bandeja.Visible=true;
        bandeja.DoubleClick+=(s,e)=>AbrirAjustes();
        PrepararAvisos(opciones);
        ConstruirInterfaz(opciones);
        Idioma.Vincular(this);
        Idioma.Menus(menu.Items);
        Idioma.Menus(menuTemas.Items);
        tabla.CellFormatting+=(s,e)=>{if(e.Value is string)e.Value=Idioma.T((string)e.Value);};
    }
    void ReiniciarLectura(){
        if(cerrandoDex||IsDisposed)return;
        var area=ObtenerAreaJuego();
        var hud=new Rectangle(area.Left,area.Top,Math.Min(440,area.Width),Math.Min(76,area.Height));
        if(gps.Checked&&!area.IsEmpty&&Lectura.RotuloTapado(hud)){
            // Do not discard confirmed context or the current battle because the HUD is obscured.
            reintentarLectura=DateTime.MinValue;
            if(!panel.EnCaptura)PausarLecturaUbicacion(area,hud,false);
            return;
        }
        revision++;
        LimpiarCombate();
        lecturaZona.Reiniciar();
        panel.ContextoEvs("",-1,null);
        ultimaRutaLegible=null;
        ultimaExploracion=ultimaPesca=DateTime.MinValue;
        reintentarLectura=proximaUbicacionEnCombate=DateTime.MinValue;
        proximaLecturaAvisos=ventanaInciertaDesde=capturaInciertaDesde=DateTime.MinValue;
        proximoAviso=volverALeerPvP=hastaEspectador=DateTime.MinValue;
        valido=false;
        Actualizar();
        lecturaInciertaDesde=DateTime.MinValue;
        panel.ReiniciarPresentacionZona();
        panel.Reiniciando();
        var juego=ObtenerAreaJuego();
        if(!juego.IsEmpty)panel.Anclar(juego,new Rectangle(juego.Left,juego.Top,Math.Min(440,juego.Width),Math.Min(76,juego.Height)));
    }
    void AbrirAjustes(){panel.Hide();Show();WindowState=FormWindowState.Normal;Activate();}
    static string Ciudad(string texto){
        return Regex.IsMatch(texto,@"\b(?:ciudad\s+porcelana|castelia\s+city)\b",RegexOptions.IgnoreCase)?"Ciudad Porcelana":null;
    }
    static string NumeroRuta(string texto){
        foreach(var linea in texto.Split('\n').Where(s=>!string.IsNullOrWhiteSpace(s)).Take(2)){
            var m=Regex.Match(Normalizar(linea),@"^[^\p{L}\d]{0,6}(?:(?:kanto|johto|hoenn|sinnoh|teselia|unova)\s*[·:|–-]\s*)?(?:ruta(?:\s+(?:maritima|acuatica))?|(?:sea\s+)?route)\s+([0-9il|](?:['’]?[0-9il|]){0,2})(?![\p{L}\d|]|['’][0-9il|])");
            if(!m.Success)continue;
            string numero=Regex.Replace(m.Groups[1].Value.Replace("'","").Replace("’",""),@"[il|]","1",RegexOptions.IgnoreCase);
            return int.Parse(numero).ToString();
        }
        return null;
    }
    async System.Threading.Tasks.Task Leer(){
        if(cerrandoDex||vinculando||panel.MenuTemas.Visible)return;
        Rectangle juego=ObtenerAreaJuego();
        if(juego.IsEmpty){
            if(ClienteEnTransicion()&&panel.Visible&&!lectorEnJuego.IsEmpty){
                var ahora=DateTime.UtcNow;
                if(ventanaInciertaDesde==DateTime.MinValue)ventanaInciertaDesde=ahora;
                if(ahora-ventanaInciertaDesde<TimeSpan.FromMilliseconds(450))return;
            }
            ventanaInciertaDesde=DateTime.MinValue;
            ultimaExploracion=DateTime.MinValue;
            if(!lectorEnJuego.IsEmpty){
                LimpiarCombate();
                recontarAlVolver=true;
                lectorEnJuego=Rectangle.Empty;
            }
            panel.Hide();return;
        }
        ventanaInciertaDesde=DateTime.MinValue;
        var ventana=Lectura.VentanaJuego;
        if(ventana!=IntPtr.Zero&&ventana!=ultimaVentanaJuego){
            if(ultimaVentanaJuego!=IntPtr.Zero){
                lecturaZona.Reiniciar();
                region.SelectedIndex=-1;
            }
            ultimaVentanaJuego=ventana;
        }
        if(juego!=lectorEnJuego){
            lectorEnJuego=juego;
            reintentarLectura=DateTime.MinValue;
        }
        if(DateTime.UtcNow<reintentarLectura)return;
        if(Visible)Hide();
        if(!panel.Visible&&(!auto.Checked||!espectadorConfirmado)){
            if(lecturaZona.TieneZona)
                PintarZona(lecturaZona.Ciudad,lecturaZona.Numero,lecturaZona.Hora,lecturaZona.Estacion,"",lecturaZona.Pendiente(DateTime.UtcNow));
            else panel.Datos("PokéMMO","Ubicación del jugador",new string[0][],"Leyendo el rótulo.");
            panel.Anclar(juego,zonas.Values.Concat(new[]{new Rectangle(juego.Left,juego.Top,Math.Min(440,juego.Width),Math.Min(76,juego.Height))}).ToArray());
        }
        int version=revision;
        if(auto.Checked&&await MostrarCombate(juego,version)){
            if(SigueEnJuego(juego,version))lecturaZona.MantenerEnCombate(DateTime.UtcNow);
            if(gps.Checked&&!lecturaZona.TieneZona&&SigueEnJuego(juego,version)&&DateTime.UtcNow>=proximaUbicacionEnCombate){
                proximaUbicacionEnCombate=DateTime.UtcNow.AddSeconds(1);
                await LeerUbicacion(juego,version,true);
            }
            return;
        }
        panel.RestaurarVistaExploracion();
        valido=false;Actualizar();
        await LeerUbicacion(juego,version,false);
        if(!IsDisposed&&ObtenerAreaJuego()==juego&&lecturaZona.TieneZona&&!lecturaZona.Pendiente(DateTime.UtcNow)
            &&(!gps.Checked||!Lectura.RotuloTapado(new Rectangle(juego.Left,juego.Top,Math.Min(440,juego.Width),Math.Min(76,juego.Height)))))
            ultimaExploracion=DateTime.UtcNow;
    }
    static bool EsRutaCorta(string numero){return numero!=null&&numero.Length==1;}
    static bool RecuperaDigitoRuta(string completa,string principal,string alterna){
        if(completa==null||completa.Length!=2||RegionDeRuta(completa,null)==null&&!RutaCompatible(completa,"Kanto"))return false;
        return (EsRutaCorta(principal)||EsRutaCorta(alterna))&&
            new[]{principal,alterna}.All(n=>n==null||n==completa||EsRutaCorta(n)&&completa.StartsWith(n,StringComparison.Ordinal));
    }

    void PausarLecturaUbicacion(Rectangle juego,Rectangle hud,bool soloContexto){
        lecturaZona.Pausar();
        ultimaExploracion=DateTime.MinValue;
        if(soloContexto)return;
        panel.UbicacionCubierta();
        panel.Anclar(juego,zonas.Values.Concat(new[]{hud}).ToArray());
    }
    async System.Threading.Tasks.Task LeerUbicacion(Rectangle juego,int version,bool soloContexto){
        var hud=new Rectangle(juego.Left,juego.Top,Math.Min(440,juego.Width),Math.Min(76,juego.Height));
        if(gps.Checked&&Lectura.RotuloTapado(hud)){
            PausarLecturaUbicacion(juego,hud,soloContexto);return;
        }
        string texto=await LeerArea(hud,juego);
        if(version!=revision||IsDisposed||ObtenerAreaJuego()!=juego)return;
        string ciudad=gps.Checked?NombreZona(texto):null;
        string lectura=gps.Checked?NumeroRuta(texto):null;
        string pistaRegion=gps.Checked?RegionExplicita(texto)??RegionDeLugar(ciudad):null;
        string alternativa=null;
        Rectangle zonaMarcada;
        if(gps.Checked&&ciudad==null&&(lectura==null||pistaRegion==null)){
            var regionDirecta=RegionDeRuta(lectura,null);
            bool rutaClara=lectura!=null&&regionDirecta!=null&&!Regex.IsMatch(lectura,@"(.)\1")&&Regex.IsMatch(Normalizar(PrimeraLinea(texto)),@"\b(?:ch|canal|channel)\s*\d+\b");
            if(rutaClara)alternativa=lectura;
            else{
                var cabecera=Rectangle.Intersect(hud,new Rectangle(hud.Left,hud.Top+4,Math.Min(395,hud.Width),35));
                string segundo=await LeerArea(cabecera,juego,3);
                if(pistaRegion==null)pistaRegion=RegionDelHud(segundo);
                alternativa=NumeroRuta(segundo);
                ciudad=NombreZona(segundo);
                if(alternativa==null&&ciudad==null){
                    segundo=await LeerArea(cabecera,juego,3,true);
                    if(pistaRegion==null)pistaRegion=RegionDelHud(segundo);
                    alternativa=NumeroRuta(segundo);
                    ciudad=NombreZona(segundo);
                }
                if(alternativa==null&&ciudad==null&&zonas.TryGetValue("ruta",out zonaMarcada)&&zonaMarcada!=cabecera){
                    segundo=await LeerArea(zonaMarcada,juego,3);
                    if(pistaRegion==null)pistaRegion=RegionDelHud(segundo);
                    alternativa=NumeroRuta(segundo);
                    ciudad=NombreZona(segundo);
                }
                if(pistaRegion==null)pistaRegion=RegionDeLugar(ciudad);
            }
        }
        if(gps.Checked&&lectura==null&&alternativa==null&&
            PuedeSerPisoDudoso(ciudad,lecturaZona.Ciudad,region.Text)){
            var sector=Rectangle.Intersect(hud,new Rectangle(hud.Left,hud.Top+3,Math.Min(415,hud.Width),38));
            if(sector.Width>0&&sector.Height>0&&(!panel.Visible||!panel.Bounds.IntersectsWith(sector))){
                string altoContraste;
                using(var imagen=CapturarArea(sector))altoContraste=await Lectura.TextoClaro(imagen,198);
                var claro=NombreZona(altoContraste);
                var regionClara=RegionDeLugar(claro);
                if(PisoCatalogado(claro,regionClara??region.Text)){
                    ciudad=claro;pistaRegion=regionClara??pistaRegion;
                }
            }
        }
        if(gps.Checked&&(ciudad==null||!Ubicaciones.Any(f=>f[1]==BaseZona(ciudad)))&&
            (lectura==null&&alternativa==null||EsRutaCorta(lectura)||EsRutaCorta(alternativa))&&
            (!panel.Visible||!panel.Bounds.IntersectsWith(hud))){
            using(var imagen=CapturarArea(hud)){
                string claro=await Lectura.TextoClaro(imagen,198);
                var lugar=NombreZona(claro);
                if(lectura==null&&alternativa==null&&lugar!=null&&Ubicaciones.Any(f=>f[1]==BaseZona(lugar))){
                    ciudad=lugar;pistaRegion=RegionDelHud(claro)??pistaRegion;
                }else if(ciudad==null){
                    string completa=NumeroRuta(claro);
                    if(lectura==null&&alternativa==null){
                        alternativa=completa;
                        if(completa!=null)pistaRegion=RegionDelHud(claro)??pistaRegion;
                    }else if(RecuperaDigitoRuta(completa,lectura,alternativa)&&
                        NumeroRuta(await Lectura.TextoClaro(imagen,185))==completa){
                        lectura=alternativa=completa;
                        pistaRegion=RegionDelHud(claro)??pistaRegion;
                    }
                }
            }
        }
        if(version!=revision||IsDisposed||ObtenerAreaJuego()!=juego)return;
        if(gps.Checked&&Lectura.RotuloTapado(hud)){
            PausarLecturaUbicacion(juego,hud,soloContexto);return;
        }
        bool numeroCoincidente=lectura!=null&&lectura==alternativa;
        var ahora=DateTime.UtcNow;
        bool lecturaVencida=lecturaZona.Pendiente(ahora);
        string numero=gps.Checked?(numeroCoincidente||lecturaVencida?lectura??alternativa:ResolverRuta(alternativa??lectura,lectura)):(Regex.IsMatch(ruta.Text,@"^\d+$")?ruta.Text:null);
        if(!gps.Checked&&numero==null)ciudad=ruta.Text;
        string regionAnterior=region.Text, ciudadAnterior=lecturaZona.Ciudad, numeroAnterior=lecturaZona.Numero;
        if(gps.Checked){
            string regionHud=pistaRegion??RegionDeLugar(ciudad);
            if(numero!=null&&(regionAnterior=="Hoenn"||regionAnterior=="Sinnoh")&&
                (regionHud==null||regionHud==regionAnterior)&&!RutaCompatible(numero,regionAnterior)){
                var prueba=new[]{lectura,alternativa}.FirstOrDefault(n=>n!=null&&RutaCompatible(n,regionAnterior));
                if(prueba!=null||numero.Length<3){numero=prueba;regionHud=regionAnterior;}
            }
            if(regionHud!=null&&numero!=null&&!RutaCompatible(numero,regionHud)){
                numero=lectura!=null&&RutaCompatible(lectura,regionHud)?lectura:
                    alternativa!=null&&RutaCompatible(alternativa,regionHud)?alternativa:null;
            }
            ciudad=ConservarPiso(ciudad,regionHud==null||regionHud==regionAnterior?ciudadAnterior:null,regionAnterior);
            string deducida=InferirRegion(regionHud,ciudad,numero,region.Text,lecturaZona.Ciudad,lecturaZona.Numero,lecturaVencida);
            if(!string.IsNullOrEmpty(deducida))ConfirmarRegion(deducida);
            else if(lecturaVencida&&(ciudad!=null||numero!=null))region.SelectedIndex=-1;
            if(numero!=null&&!RutaCompatible(numero,region.Text)&&numero.Length<3&&
                (region.Text=="Hoenn"||region.Text=="Sinnoh"))numero=null;
            ultimaRutaLegible=numero;
        }
        bool coincide=numero!=null&&numero==lectura&&numero==alternativa;
        lecturaZona.Actualizar(region.Text,ciudad,numero,ColumnaHora(texto),Estacion(texto),ahora,!gps.Checked||coincide);
        if(soloContexto)return;
        if(pistaRegion!=null&&!lecturaZona.TieneZona){
            panel.DatosZona(null,"Encuentros",pistaRegion,new string[0][],"Actualizando ubicación.",ahora);
            panel.Anclar(juego,hud);
            return;
        }
        var obstaculos=zonas.Values.Concat(new[]{hud}).ToArray();
        bool cambio=region.Text!=regionAnterior||lecturaZona.Ciudad!=ciudadAnterior||lecturaZona.Numero!=numeroAnterior;
        string pesca="";
        if(cambio){
            PintarZona(lecturaZona.Ciudad,lecturaZona.Numero,lecturaZona.Hora,lecturaZona.Estacion,"",lecturaZona.Pendiente(ahora));
            panel.Anclar(juego,obstaculos);
        }
        if((ciudad!=null||numero!=null)&&ciudad==lecturaZona.Ciudad&&numero==lecturaZona.Numero
            &&zonas.TryGetValue("pesca",out zonaMarcada)){
            int versionUbicacion=revision;
            pesca=await LeerArea(zonaMarcada,juego);
            if(versionUbicacion!=revision||IsDisposed||ObtenerAreaJuego()!=juego)return;
        }
        if(!cambio||DetectarCana(pesca)!=null){
            PintarZona(lecturaZona.Ciudad,lecturaZona.Numero,lecturaZona.Hora,lecturaZona.Estacion,pesca,lecturaZona.Pendiente(DateTime.UtcNow));
            panel.Anclar(juego,obstaculos);
        }
    }
    async System.Threading.Tasks.Task<string> LeerArea(Rectangle area,Rectangle juego,int escala=2,bool chat=false){
        if(!juego.Contains(area)||panel.Visible&&panel.Bounds.IntersectsWith(area))return "";
        using(var imagen=CapturarArea(area))return await Lectura.Texto(imagen,escala,chat);
    }
    void Actualizar(){
        tasa.Enabled=!auto.Checked&&especie.SelectedIndex==0;
        if(alfaEnCombate){resultado.Text=MensajeCapturaAlfa;return;}
        if((auto.Checked&&!valido)||hp.Value<=0){resultado.Text="Sin estimación de captura.";return;}
        resultado.Text=string.Join(Environment.NewLine,Probabilidades((int)turno.Value).Select(f=>f[0]+"   "+f[1]));
    }
        static int PruebaOCR(){
        using(var b=new Bitmap(410,70)){
            using(var g=Graphics.FromImage(b))
            using(var f=new Font("Segoe UI",20)){g.Clear(Color.White);g.DrawString("Ciudad Carmín VILLA CH 5",f,Brushes.Black,0,0);g.DrawString("Mie 14:54 Invierno",f,Brushes.Black,0,32);}
            var tarea=Lectura.Texto(b);
            var limite=DateTime.UtcNow.AddSeconds(20);
            while(!tarea.IsCompleted&&DateTime.UtcNow<limite){Application.DoEvents();System.Threading.Thread.Sleep(15);}
            if(!tarea.IsCompleted)return 4;
            string texto=tarea.GetAwaiter().GetResult();
            if(NombreZona(texto)!="Ciudad Carmín"||ColumnaHora(texto)!=6||Estacion(texto)!="Invierno")return 5;
        }
        using(var b=new Bitmap(282,90)){
            using(var g=Graphics.FromImage(b))
            using(var fuente=new Font("Segoe UI",11,GraphicsUnit.Pixel))
            using(var color=new SolidBrush(Color.FromArgb(219,146,122))){
                g.Clear(Color.FromArgb(21,21,32));
                g.DrawString("[Combate] ¡Un Growlithe salvaje!",fuente,color,3,4);
                g.DrawString("[Combate] ¡Turno 1 comenzado!",fuente,color,3,26);
                g.DrawString("[Combate] ¡Turno 2 comenzado!",fuente,color,3,50);
            }
            var tarea=Lectura.Texto(b,2,true);
            var limite=DateTime.UtcNow.AddSeconds(20);
            while(!tarea.IsCompleted&&DateTime.UtcNow<limite){Application.DoEvents();System.Threading.Thread.Sleep(15);}
            return tarea.IsCompleted&&TurnoChat(tarea.GetAwaiter().GetResult())==2?0:23;
        }
    }
    [STAThread] public static int Main(string[] args){
        Lectura.ConfigurarMonitores();Application.EnableVisualStyles();
        try{using(var form=new Dex()){
            if(args.Contains("--route-sprites-test"))return form.panel.PruebaSpritesRuta()?0:86;
            if(args.Contains("--ev-manual-region-test"))return form.panel.ProbarRegionEvManual()?0:94;
            if(args.Contains("--occlusion-test"))return form.panel.ProbarUbicacionCubierta()?0:93;
            if(args.Contains("--tabs-test"))return form.panel.ProbarPestanasFijas()?0:87;
            if(args.Contains("--plateado-test")){
                const string hud="Monte Plateado (Zona Externa) CIUDAD · CH 5\nJue 01:45 · Invierno · Despejado";
                const string exterior="Monte Plateado (Exterior)";
                foreach(string entrada in new[]{hud,"Monte Plateado (Zona Externa","Monte Plateado Zona Externa CIUDAD CH 5","Mt. Silver (Outside) CITY CH 5","Mt. Silver (Outer Area) CITY CH 5"}){
                    string lugar=NombreZona(entrada);
                    if(lugar==null||!PisoCatalogado(lugar,"Johto")||ResolverSubzona("Johto",lugar)!=exterior)return 88;
                }
                if(RegionDelHud(hud)!="Johto"||ColumnaHora(hud)!=7||Estacion(hud)!="Invierno"||
                    ResolverSubzona("Johto",NombreZona("Cueva del Monte Plateado (1F) SUBTERRÁNEO CH 5"))!="Cueva del Monte Plateado (1F)")return 89;
                form.ConfirmarRegion("Johto");
                form.panel.HordasPrimero=false;
                form.PintarZona(NombreZona(hud),null,ColumnaHora(hud),Estacion(hud),"",false);
                if(!form.panel.ProbarFilasPlateado(false))return 90;
                form.panel.HordasPrimero=true;
                form.PintarZona(NombreZona(hud),null,ColumnaHora(hud),Estacion(hud),"",false);
                if(!form.panel.ProbarFilasPlateado(true))return 91;
                var tabla=form.catalogoPorZona["Johto|"+exterior];
                return Filtrar(tabla,"Hierba",6,"Invierno").Any(x=>x[0]=="Sneasel")?92:0;
            }
            if(args.Contains("--ev-test")){
                if(!form.panel.PruebaEvs())return 84;
                foreach(int modo in new[]{1,2}){
                    Idioma.Actual=modo;Idioma.Refrescar(form);
                    if(Idioma.T("En combate. Buena suerte.")=="En combate. Buena suerte."||Idioma.T("Velocidad")=="Velocidad")return 85;
                }
                Idioma.Actual=0;return 0;
            }
            if(args.Length>0&&args[0]=="--alfa-test"){
                if(form.RivalVisible("Alpha Lucario Lv. 64")!="Lucario"||form.RivalDelAviso("¡Un Lucario Alfa salvaje!")!="Lucario"
                    ||!AlfaEnTexto("Lucario (Alfa) Nv. 64","Lucario")||AlfaEnTexto("Ruinas Alfa","Lucario"))return 81;
                form.ActivarRival("Lucario",50);form.alfaEnCombate=true;form.salvajeConfirmado=true;
                form.Actualizar(); if(form.Probabilidades(2,true).Length!=0||form.resultado.Text!="No hay porcentaje confirmado durante los Alfas.")return 82;
                form.LimpiarCombate();
                return form.alfaEnCombate||form.Probabilidades(2,true).Length!=23?83:0;
            }
            if(args.Length>0&&args[0]=="--avisos-test")return form.ProbarAvisos(args.Skip(1).FirstOrDefault());
            if(args.Contains("--ocr-test")){return PruebaOCR();}
            if(args.Contains("--lifecycle-test")){
                bool cerrado=false;
                form.ShowInTaskbar=false;form.Opacity=0;
                form.Shown+=(s,e)=>form.BeginInvoke(new Action(()=>form.salirDex.PerformClick()));
                form.FormClosed+=(s,e)=>cerrado=form.cerrandoDex;
                Application.Run(form);
                return cerrado?0:77;
            }
            if(args.Contains("--sprites-local-test")){
                using(var iconos=new IconosBalls())return iconos.BuscarRomLocal("")==23&&iconos.ProbarSpritesOriginales()==23?0:79;
            }
            if(args.Contains("--test")){
                double nidoDespierto=Chance(2.7,45,3.6,1);
                if(Math.Abs(nidoDespierto-62.38588)>.001||Chance(2.7,45,3.6,2)!=100||
                   Math.Abs(Chance(2.7,45,3.6,1.5)-nidoDespierto*1.5)>.001||
                   Chance(100,45,3.6,2)>=100)return 63;
                foreach(string frase in new[]{"se ha dormido","está dormido","se durmió","se ha congelado","fell asleep","was frozen"})
                    if(form.EstadoDelRival("Tauros salvaje "+frase+"!","Tauros")!=1)return 64;
                foreach(string frase in new[]{"ha sido gravemente envenenado","sufre parálisis","está quemado","was badly poisoned"})
                    if(form.EstadoDelRival("Tauros "+frase+"!","Tauros")!=2)return 64;
                if(form.EstadoDelRival("Tauros se ha dormido.\nTauros se ha despertado.","Tauros")!=0||
                   form.EstadoDelRival("Tauros ha sido quemado.\n¡Un Tauros salvaje!","Tauros").HasValue)return 65;
                form.entornoCaptura.SelectedIndex=3;
                if(form.Probabilidades(2)[15][1]==form.Probabilidades(2)[0][1]||
                   form.Probabilidades(2)[11][1]==form.Probabilidades(2)[0][1])return 66;
                form.entornoCaptura.SelectedIndex=2;
                if(form.Probabilidades(2)[15][1]!=form.Probabilidades(2)[0][1])return 66;
                form.entornoCaptura.SelectedIndex=0;
                if(form.region.SelectedIndex!=-1||
                    RegionDelHud("Ciudad Porcelana CIUDAD · CH 5")!="Teselia"||
                    RegionDelHud("Ciudad Porceiana CIUDAD · CH 5")!="Teselia"||
                    RegionDelHud("Castelia City CITY CH 5")!="Teselia"||
                    RegionDelHud("Ciudad Carmín VILLA CH 5")!="Kanto"||
                    RegionDelHud("Ciudad Olivo CIUDAD CH 5")!="Johto"||
                    RegionDelHud("Ciudad Portual CIUDAD CH 5")!="Hoenn"||
                    RegionDelHud("Ciudad Jubileo CIUDAD CH 5")!="Sinnoh"||
                    RegionDelHud("Mapa de Unova")!="Teselia"||
                    RegionDeRuta("6","Teselia")!="Teselia")return 61;
                if(Lectura.TamanoOcr(new Size(2400,600),3,2600)!=new Size(2600,650)||
                   Lectura.TamanoOcr(new Size(160,20),2,2600)!=new Size(320,40)||
                   NumeroRuta("Ruta ١٨")!=null||
                   TurnoChat("[Combate] ¡Turno 7 comenzado!\n[Combate] ¡Ya está! ¡Snorlax atrapado!")!=0||
                   form.RivalDelChat("[Combate] ¡Un Snorlax salvaje!\n[Combate] ¡Ya está! ¡Snorlax atrapado!")!=null)return 35;
                using(var pixel=new Bitmap(1,1)){
                    if(Lectura.SaludEnHUD(pixel).HasValue)return 36;
                }
                if(NombreZona("Cueva Celeste (B1F) SUBTERRÁNEO · CH 5")!="Cueva Celeste (B1F)"||
                   NombreZona("Cerulean Cave (1F) UNDERGROUND CH 5")!="Cueva Celeste (1F)"||
                   RegionDelHud("Cerulean Cave (B1F) UNDERGROUND CH 5")!="Kanto"||
                   NombreZona("Cueva Granito (B2F) SUBTERRÁNEO CH 5")!="Cueva Granito (B2F)"||
                   RegionDelHud("Cueva Electrorroca (B1F) SUBTERRÁNEO CH 5")!="Teselia"||
                   RegionDelHud("Calle Victoria (B1F) SUBTERRÁNEO CH 5")!=null||
                   !form.catalogoPorZona.ContainsKey("Kanto|Cueva Celeste (1F)")||
                   !form.catalogoPorZona["Kanto|Cueva Celeste (B1F)"].Any(f=>f[2]=="Snorlax"&&f[4]=="59-60"))return 31;
                foreach(var lugar in Ubicaciones){
                    if(NombreZona(lugar[1]+" SUBTERRÁNEO CH 5")!=lugar[1]||
                       NombreZona(lugar[2]+" UNDERGROUND CH 5")!=lugar[1])return 32;
                }
                var hordas=Filtrar(form.catalogoPorZona["Kanto|6"],"Hordas",6,"Invierno");
                if(!hordas.Any(f=>f[1].Contains("Hierba ×3")&&f[1].Contains("%"))||
                   !hordas.Any(f=>f[1].Contains("Surf ×5")&&f[1].Contains("%"))||
                   hordas.Any(f=>!f[1].Contains("×3")&&!f[1].Contains("×5")))return 33;
                int primeraTriple=Array.FindIndex(hordas,f=>f[1].Contains("×3"));
                if(hordas.Skip(primeraTriple).Any(f=>f[1].Contains("×5")))return 71;
                var hordasTeselia=Filtrar(form.catalogoPorZona["Teselia|11"],"Hordas",6,"Invierno");
                if(hordasTeselia.Length==0||hordasTeselia.Any(f=>f[1].Contains("×3")))return 72;
                string piso1=NombreZona("Calle Victoria (1F) SUBTERRÁNEO CH 5");
                string piso3=NombreZona("Victory Road 3F UNDERGROUND CH 5");
                if(piso1!="Calle Victoria (1F)"||piso3!="Calle Victoria (3F)"
                    ||ResolverSubzona("Sinnoh",NombreZona("Iron Island (BIF East) UNDERGROUND CH 5"))!="Isla Hierro (B1F Este)"
                    ||ResolverSubzona("Teselia",NombreZona("Victory Road (Outside)"))!="Calle Victoria (Exterior)"
                    ||!Enumerable.Range(1,7).All(n=>form.catalogoPorZona.ContainsKey("Teselia|Calle Victoria ("+n+"F)")))return 73;
                var plantas1=Filtrar(form.catalogoPorZona["Teselia|"+piso1],"Todos",6,"Invierno");
                var plantas3=Filtrar(form.catalogoPorZona["Teselia|"+piso3],"Todos",6,"Invierno");
                if(plantas1.Length==0||plantas1.Select(f=>string.Join("|",f)).SequenceEqual(plantas3.Select(f=>string.Join("|",f))))return 74;
                foreach(var sub in Subzonas){
                    string leido=NombreZona(sub[3]+" SUBTERRÁNEO CH 5");
                    if(leido==null||ResolverSubzona(sub[0],leido)!=sub[3]||!form.catalogoPorZona.ContainsKey(sub[0]+"|"+sub[3]))return 75;
                }
                if(!form.registros.All(f=>form.tasas.ContainsKey(f[2]))||form.tasas["Durant"]!=90||
                    form.RivalVisible("D�'rant Nv..42",true)!="Durant")return 79;
                using(var respaldo=new IconosPokemon(false)){
                    foreach(string nombre in form.registros.Select(f=>f[2]).Concat(form.tasas.Keys).Distinct()){
                        var sprite=respaldo.Buscar(nombre) as Bitmap;
                        if(sprite==null||!Enumerable.Range(0,sprite.Height).Any(y=>
                            Enumerable.Range(0,sprite.Width).Any(x=>sprite.GetPixel(x,y).A>0)))return 77;
                    }
                }
                string pisoConfirmado="Calle Victoria (1F)";
                if(InferirRegion(null,"Calle Victoria (2F)",null,"Teselia",pisoConfirmado,null,true)!="Teselia"||
                    InferirRegion(null,null,"11","Teselia",null,"11",true)!="Teselia"||
                    InferirRegion("Sinnoh","Calle Victoria (2F)",null,"Teselia",pisoConfirmado,null,true)!="Sinnoh"||
                    form.ConservarPiso(NombreZona("Calle Victoria F SUBTERRÁNEO CH 5"),pisoConfirmado,"Teselia")!=null||
                    form.ConservarPiso(NombreZona("Calle Victoria (F)"),null,"Teselia")!="Calle Victoria"||
                    form.ConservarPiso(NombreZona("Calle Victoria (2F)"),pisoConfirmado,"Teselia")!="Calle Victoria (2F)")return 78;
                string buceo=NombreZona("Bajo EI Agua (Ruta 128) SUBMARINO CH 5");
                if(buceo!="Bajo el agua (Ruta 128)"||RegionDelHud(buceo)!="Hoenn"
                    ||NumeroRuta(buceo)!=null||form.catalogoPorZona.ContainsKey("Hoenn|"+buceo)
                    ||!form.catalogoPorZona["Hoenn|Bajo el agua (Ruta 124)"].Any(f=>f[3]=="Buceo")
                    ||!form.catalogoPorZona["Hoenn|Bajo el agua (Ruta 126)"].Any(f=>f[3]=="Buceo")
                    ||NombreZona("Cavérná'Âbisal SUBTERRÁNEO CH 5")!="Caverna Abisal"
                    ||!form.catalogoPorZona["Hoenn|Caverna Abisal"].Any(f=>f[2]=="Graveler"&&f[3]=="Golpe Roca"))return 80;
                var zona=new LecturaZona();
                var instante=new DateTime(2026,12,7,17,7,0,DateTimeKind.Utc);
                zona.Actualizar("Kanto",null,"6",6,"Invierno",instante);
                zona.Actualizar("Kanto","Ciudad Carmín",null,6,null,instante.AddMilliseconds(225));
                if(zona.Numero!="6")return 20;
                zona.Actualizar("Kanto","Ciudad Carmín",null,-1,null,instante.AddMilliseconds(450));
                zona.Actualizar("Kanto",null,"11",6,null,instante.AddMilliseconds(675));
                zona.Actualizar("Kanto",null,"11",-1,null,instante.AddMilliseconds(900));
                zona.Actualizar("Kanto",null,null,-1,null,instante.AddSeconds(8));
                if(zona.Numero!="11"||zona.Hora!=6||zona.Estacion!="Invierno"||!zona.Pendiente(instante.AddSeconds(8))||
                    NumeroRuta("•\nRuta ll RUTA · CH 5")!="11"||NumeroRuta("Ruta 1l RUTA")!="11")return 21;
                zona.Actualizar("Kanto",null,"11",6,"Invierno",instante.AddSeconds(9));
                if(zona.Pendiente(instante.AddSeconds(9)))return 22;
                if(form.RivalDelAviso("¡Un Mankey salvaje!")!="Mankey"||
                    form.RivalDelAviso("Mankey salvaje!")!="Mankey"||
                    form.RivalVisible("Spearow Nv. 19 ♀")!="Spearow"||
                    TurnoChat("[Combate] ¡Un Spearow salvaje!\n[Combate] ¡Turno 1 comenzado!\n[Combate] ¡Turno 2 comenzado!")!=2||
                    TurnoChat("Turn 6 started!\nYou got away safely!")!=0)return 16;
                form.especie.SelectedItem="Spearow";form.hp.Value=100;
                var primero=form.Probabilidades(1);var segundo=form.Probabilidades(2);
                if(primero.First(f=>f[0]=="Buceo Ball")[1]!=primero[0][1]||
                    primero.First(f=>f[0]=="Safari Ball")[1]!="Solo Safari"||
                    primero.First(f=>f[0]=="Cebo Ball")[1]!=primero[0][1]+" · base")return 34;
                if(primero[3][1]==segundo[3][1]||primero[4][1]==segundo[4][1]||primero[0][1]!=segundo[0][1]||
                   primero[2][1]!=segundo[2][1]||!form.Probabilidades(0)[3][1].Contains("Luego")||
                   form.Probabilidades(0)[4][1]!="Turno pendiente")return 17;
                var clasificadas=form.Probabilidades(1,true);
                if(clasificadas.Length!=23||primero.Length!=23||clasificadas.Any(f=>f[0]=="Master Ball")||clasificadas[0][0]!="Veloz Ball"||
                    Array.FindIndex(clasificadas,f=>f[0]=="Ultra Ball")>=Array.FindIndex(clasificadas,f=>f[0]=="Poké Ball")||
                    form.RivalDelChat("[Combate] ¡Un Growlithe salvaje!\n[Combate] ¡Escapas sin problemas!\n[Combate] ¡Un Spearow salvaje!\n[Combate] ¡Turno 1 comenzado!")!="Spearow"||
                    TurnoChat("[Combate] ¡Turno l comenzado!\n[Combate] ¡La tormenta zarandea al Growlithe salvaje!")!=1)return 24;
                if(form.RivalDelChat("[Combate] iEl Rattata salvaje se ha dormido!")!="Rattata"||
                    form.EstadoDelRival("[Combate] ¡El Rattata salvaje se ha dormido!","Rattata")!=1||
                    form.EstadoDelRival("[Combate] ¡El Grimer salvaje sufre parálisis!","Grimer")!=2||
                    form.EstadoDelRival("[Combate] ¡Breloom ha sido gravemente envenenado!","Grimer").HasValue)return 30;
                foreach(var clave in form.catalogoPorZona.Keys){
                    string[] partes=clave.Split('|');
                    if(!Regex.IsMatch(partes[1],@"^\d+$"))continue;
                    if(NumeroRuta("Ruta "+partes[1]+" RUTA · CH 5")!=partes[1]||
                       NumeroRuta("Sea Route "+partes[1]+" CH 5")!=partes[1]||
                       NumeroRuta("Ruta marítima "+partes[1])!=partes[1]||
                       !RutaCompatible(partes[1],partes[0]))return 25;
                }
                zona.Actualizar("Kanto",null,"16",6,"Invierno",instante.AddSeconds(10),true);
                zona.Actualizar("Kanto",null,"17",6,"Invierno",instante.AddSeconds(11),true);
                if(zona.Numero!="17"||NumeroRuta("Ruta l7 RUTA · CH 5")!="17")return 26;
                if(form.catalogoPorZona.Keys.Count(k=>Regex.IsMatch(k,@"\|\d+$"))!=130||!form.catalogoPorZona.ContainsKey("Kanto|6"))return 18;
                if(!Filtrar(form.catalogoPorZona["Kanto|6"],"Todos",6,"Invierno").Any(f=>f[1]=="Señuelo")||
                   !Filtrar(form.catalogoPorZona["Kanto|6"],"Todos",6,"Invierno").Any(f=>f[0]=="Mankey"))return 19;
                form.region.SelectedItem="Kanto";
                if(form.ResolverRuta("111","11")!="11"||form.ResolverRuta("111",null)!="11"||
                    form.ResolverRuta("101",null)!="101"||form.ResolverRuta("11",null)!="11")return 15;
                if(RegionDelHud("Ciudad Iris VILLA · CH 5")!="Johto"||
                   RegionDeRuta("32","Kanto")!="Johto"||RegionDeRuta("18","")!=null||
                   RegionDeRuta("18","Kanto")!="Kanto"||!EsPvP("Combate PvP (Turno 3)")||EsPvP("¡Un Doduo salvaje!"))return 28;
                form.region.SelectedIndex=-1;
                form.ultimaRutaLegible="18";
                form.RegionPorRival("Doduo",28);
                if(form.region.Text!="Kanto")return 29;
                const string hud="Ruta 11 RUTA · CH 5 Mie 14:54 · Invierno · Despejado";
                var hierba=Filtrar(form.registros.Where(f=>f[0]=="Kanto"&&f[1]=="11").ToArray(),"Hierba",ColumnaHora(hud),Estacion(hud));
                if(ColumnaHora(hud)!=6||Estacion(hud)!="Invierno"||NombreZona("Ciudad Carmín VILLA · CH 5")!="Ciudad Carmín"
                    ||hierba.Length!=9||hierba.Any(f=>f[0]=="Drowzee")||!hierba.Any(f=>f[0]=="Sandshrew"&&f[1]=="25%"))return 13;
                var pesca=Filtrar(form.registros.Where(f=>f[0]=="Kanto"&&f[1]=="Ciudad Carmín").ToArray(),"Caña vieja",6,"Invierno");
                if(pesca.Length!=2||!pesca.Any(f=>f[0]=="Magikarp"&&f[1]=="85%")||DetectarCana("Pescando con la Caña vieja")!="Caña vieja")return 14;
                if(!Lectura.EsCliente(@"C:\Games\PokeMMO.exe","PokeMMO","GLFW30")||
                    Lectura.EsCliente(@"C:\Apps\javaw.exe","Otro MMO","GLFW30")||
                    Lectura.EsCliente(@"C:\Apps\javaw.exe","PokeMMO Guia","SunAwtFrame")||
                    Lectura.EsCliente(@"C:\Tools\PokeMMO-debug.exe","Otra ventana","WinForm")||
                    Lectura.EsCliente(@"C:\Chrome\chrome.exe","PokeMMO guía","Chrome_WidgetWin_1")||
                    !Lectura.EsCliente(@"C:\Games\PokeMMO\jre\bin\javaw.exe","PokeMMO","LWJGL")||
                    Ciudad("Ciudad Porcelana CIUDAD · CH 5")!="Ciudad Porcelana")return 11;
                if(form.vistas.Length!=2||!form.inicio.Controls.OfType<Button>()
                    .Select(boton=>boton.Text.Trim().Split('›','→')[0].Trim())
                    .SequenceEqual(new[]{"Vincular PokéMMO","Color y créditos"}))return 76;
                for(int n=0;n<form.vistas.Length;n++){
                    form.PaginaActual(n);
                    if(form.actual!=n||form.vistas[n].Parent!=form.contenido||form.BackColor.GetBrightness()>.4)return 12;
                }
                if(NumeroRuta("Ruta 213 Canal 2")!="213"||NumeroRuta("Route 101")!="101"||NumeroRuta("Ciudad Verde")!=null)return 6;
                int cantidad=form.registros.Where(r=>r[0]=="Sinnoh"&&r[1]=="213").Select(r=>r[2]).Distinct().Count();
                if(cantidad!=19)return 7;
                using(var panelPrueba=new PanelJuego()){
                    if(!panelPrueba.ProbarEncuentrosEstables())return 77;
                    if(!panelPrueba.ProbarCombateSinDestello())return 78;
                    var juego=new Rectangle(0,0,1000,720);
                    panelPrueba.Datos("Ruta 213","Sinnoh",new[]{new[]{"Tentacool","Surf"}},"");
                    for(int i=0;i<PanelJuego.Temas.Length;i++)panelPrueba.Tema(i);
                    panelPrueba.Anclar(juego);if(!panelPrueba.Visible||!juego.Contains(panelPrueba.Bounds))return 8;
                    if(panelPrueba.Left!=juego.Left||panelPrueba.Top!=juego.Top+(int)(juego.Height*.30))return 67;
                    var anterior=panelPrueba.Bounds;
                    var inferior=new Rectangle(anterior.Left,anterior.Top+120,anterior.Width,180);
                    panelPrueba.Anclar(juego,inferior);
                    if(panelPrueba.Location!=anterior.Location||panelPrueba.Bounds.IntersectsWith(inferior))return 9;
                    var pantallaSecundaria=new Rectangle(-1280,0,960,540);
                    var franjas=new[]{new Rectangle(-1280,0,440,76),new Rectangle(-1280,330,280,200)};
                    panelPrueba.Anclar(pantallaSecundaria,franjas);
                    if(!pantallaSecundaria.Contains(panelPrueba.Bounds)||franjas.Any(f=>f.IntersectsWith(panelPrueba.Bounds)))return 37;
                    panelPrueba.Hide();if(panelPrueba.Visible)return 10;
                }
                if(Math.Abs(Chance(100.0/112,35,2.5,2)-68.2189)>0.001||Chance(1,255,4,2)!=100||form.tabla.Rows.Count==0)return 2;
                using(var b=new Bitmap(100,5)){using(var g=Graphics.FromImage(b)){g.Clear(Color.Black);g.FillRectangle(Brushes.Lime,0,0,36,5);}if(Lectura.Salud(b)!=36)return 3;}
                return 0;
            }
            using(var instancia=new System.Threading.Mutex(false,@"Local\CafecitoDex.Overlay.SingleInstance")){
                bool tiene=false;
                try{
                    try{tiene=instancia.WaitOne(0);}catch(System.Threading.AbandonedMutexException){tiene=true;}
                    if(!tiene||System.Diagnostics.Process.GetProcessesByName("CafecitoDex").Any(p=>p.Id!=System.Diagnostics.Process.GetCurrentProcess().Id)){MessageBox.Show("Cafecito Dex ya está abierto. Cierra esa copia antes de abrir otra.","Cafecito Dex");return 0;}
                    Application.Run(form);
                }finally{if(tiene)instancia.ReleaseMutex();}
            }
        }return 0;}catch(Exception e){if(args.Any())Console.Error.WriteLine(e);else MessageBox.Show(e.Message,"Cafecito Dex");return 1;}
    }
}



