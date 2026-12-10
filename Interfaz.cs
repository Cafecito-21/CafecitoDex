using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class Dex {
    sealed class ColoresMenu : ProfessionalColorTable {
        readonly Color fondo,resalte,borde;
        internal ColoresMenu(int tema){
            fondo=PanelJuego.Fondos[Math.Max(0,tema)];
            resalte=ControlPaint.Light(fondo,.18f);
            borde=ControlPaint.Light(fondo,.28f);
        }
        public override Color ToolStripDropDownBackground{get{return fondo;}}
        public override Color ImageMarginGradientBegin{get{return fondo;}}
        public override Color ImageMarginGradientMiddle{get{return fondo;}}
        public override Color ImageMarginGradientEnd{get{return fondo;}}
        public override Color MenuBorder{get{return borde;}}
        public override Color MenuItemBorder{get{return borde;}}
        public override Color MenuItemSelected{get{return resalte;}}
        public override Color MenuItemSelectedGradientBegin{get{return resalte;}}
        public override Color MenuItemSelectedGradientEnd{get{return resalte;}}
        public override Color MenuItemPressedGradientBegin{get{return resalte;}}
        public override Color MenuItemPressedGradientMiddle{get{return resalte;}}
        public override Color MenuItemPressedGradientEnd{get{return resalte;}}
    }
    readonly Panel contenido=new Panel {Dock=DockStyle.Fill};
    readonly FlowLayoutPanel navegacion=new FlowLayoutPanel {Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(12,3,0,1)};
    readonly FlowLayoutPanel inicio=Pagina();
    readonly Label conexion=Nota("Abre PokéMMO o vuelve a la ventana del juego.");
    FlowLayoutPanel[] vistas;
    TableLayoutPanel estructura;
    Panel tarjetaInicio;
    Button vincularInicio, colorInicio;
    int actual;
    bool vinculando;

    static Button Accion(string texto,Action accion){
        var b=Boton(texto,accion);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
        b.Padding=new Padding(9,4,9,4);b.Cursor=Cursors.Hand;return b;
    }
    void PaginaActual(int index){
        actual=index;
        bool portada=index==0;
        navegacion.Visible=!portada;
        estructura.RowStyles[1].Height=portada?0:42;
        MinimumSize=Size.Empty;ClientSize=portada?new Size(444,335):new Size(554,465);
        for(int i=0;i<vistas.Length;i++)vistas[i].Visible=i==index;
        vistas[index].BringToFront();PintarInterfaz();
    }
    void PintarInterfaz(){
        if(vistas==null)return;
        int i=Math.Max(0,colores.SelectedIndex);
        Color baseColor=PanelJuego.Fondos[i],fila=ControlPaint.Light(baseColor,.075f),tinta=PanelJuego.Tinta(i);
        Aplicar(this,baseColor,fila,tinta);
        tarjetaInicio.BackColor=ControlPaint.Light(baseColor,.065f);
        foreach(Control hijo in tarjetaInicio.Controls)hijo.BackColor=tarjetaInicio.BackColor;
        conexion.ForeColor=tinta;
        vincularInicio.BackColor=tinta;
        vincularInicio.ForeColor=baseColor;
        vincularInicio.FlatAppearance.MouseOverBackColor=ControlPaint.Light(tinta,.12f);
        colorInicio.BackColor=baseColor;
        colorInicio.FlatAppearance.BorderColor=ControlPaint.Light(baseColor,.22f);
        colorInicio.FlatAppearance.BorderSize=1;
        tabla.EnableHeadersVisualStyles=false;tabla.BorderStyle=BorderStyle.None;tabla.BackgroundColor=baseColor;tabla.GridColor=fila;
        tabla.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;tabla.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
        tabla.ColumnHeadersDefaultCellStyle.BackColor=fila;tabla.ColumnHeadersDefaultCellStyle.ForeColor=tinta;
        tabla.DefaultCellStyle.BackColor=baseColor;tabla.DefaultCellStyle.ForeColor=ForeColor;
        tabla.DefaultCellStyle.SelectionBackColor=ControlPaint.Light(baseColor,.22f);tabla.DefaultCellStyle.SelectionForeColor=Color.White;
        tabla.AlternatingRowsDefaultCellStyle.BackColor=fila;tabla.RowTemplate.Height=25;
    }
    static void Aplicar(Control c,Color fondo,Color fila,Color tinta){
        c.BackColor=c is Button||c is ComboBox||c is NumericUpDown||c is ListBox?fila:fondo;
        c.ForeColor=Color.FromArgb(235,234,241);
        var b=c as Button;if(b!=null){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=ControlPaint.Light(fila,.16f);b.Cursor=Cursors.Hand;}
        var combo=c as ComboBox;if(combo!=null)combo.FlatStyle=FlatStyle.Flat;
        if(c is DataGridView)return;
        foreach(Control hijo in c.Controls)Aplicar(hijo,fondo,fila,tinta);
    }
    void Arrastrar(Control control){
        Point pos=Point.Empty;bool mover=false;
        control.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){pos=Point.Subtract(Cursor.Position,new Size(Location));mover=true;control.Capture=true;}};
        control.MouseMove+=(s,e)=>{if(mover)Location=Point.Subtract(Cursor.Position,new Size(pos));};
        control.MouseUp+=(s,e)=>{mover=false;control.Capture=false;};
    }
    async void VincularJuego(){
        if(vinculando)return;
        vinculando=true;revision++;panel.Hide();WindowState=FormWindowState.Minimized;
        try{
            for(int i=0;i<40&&!IsDisposed;i++){
                await System.Threading.Tasks.Task.Delay(200);
                if(IsDisposed)return;
                if(Lectura.Vincular()){panel.PosicionInicial();Hide();WindowState=FormWindowState.Normal;conexion.Text="PokéMMO vinculado. El rastreador aparece al volver al juego.";return;}
            }
            if(!IsDisposed){WindowState=FormWindowState.Normal;Show();Activate();conexion.Text="No se encontró el cliente. Abre PokéMMO en ventana, pulsa Vincular y haz clic dentro del juego.";}
        }finally{vinculando=false;}
    }
    void ConstruirInterfaz(FlowLayoutPanel opciones){
        Controls.Remove(tabs);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;TopMost=false;
        ClientSize=new Size(580,515);MinimumSize=new Size(550,430);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);bandeja.Icon=Icon;
        var raiz=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(1),Margin=Padding.Empty};
        estructura=raiz;
        raiz.RowStyles.Add(new RowStyle(SizeType.Absolute,52));raiz.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
        raiz.RowStyles.Add(new RowStyle(SizeType.Percent,100));Controls.Add(raiz);
        var cab=new Panel{Dock=DockStyle.Fill,Margin=Padding.Empty};
        var insignia=new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(15,12,27,27)};
        var nombre=new Label{Text="CAFECITO CHILL",Font=new Font("Segoe UI",8,FontStyle.Bold),Bounds=new Rectangle(49,8,215,36),TextAlign=ContentAlignment.MiddleLeft};
        cab.Controls.Add(insignia);cab.Controls.Add(nombre);Arrastrar(cab);Arrastrar(insignia);Arrastrar(nombre);
        var ventana=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Right,WrapContents=false,Padding=new Padding(0,5,5,0)};
        ventana.Controls.Add(Accion("—",()=>WindowState=FormWindowState.Minimized));ventana.Controls.Add(Accion("×",Close));foreach(Control c in ventana.Controls){c.AutoSize=false;c.Size=new Size(37,30);c.Padding=Padding.Empty;}cab.Controls.Add(ventana);
        raiz.Controls.Add(cab,0,0);raiz.Controls.Add(navegacion,0,1);raiz.Controls.Add(contenido,0,2);
        vistas=new[]{inicio,opciones};
        foreach(var v in vistas){v.Padding=new Padding(20,12,20,12);contenido.Controls.Add(v);}
        navegacion.Controls.Add(Accion("‹  Inicio",()=>PaginaActual(0)));
        tarjetaInicio=new Panel{Size=new Size(398,137),Margin=new Padding(2,6,0,15)};
        tarjetaInicio.Paint+=(s,e)=>{
            using(var borde=new Pen(ControlPaint.Light(tarjetaInicio.BackColor,.16f)))
                e.Graphics.DrawRectangle(borde,0,0,tarjetaInicio.Width-1,tarjetaInicio.Height-1);
            using(var acento=new SolidBrush(PanelJuego.Tinta(colores.SelectedIndex)))
                e.Graphics.FillRectangle(acento,0,0,3,tarjetaInicio.Height);
        };
        var titular=new Label{Text="Cafecito Dex",Font=new Font("Segoe UI",26,FontStyle.Bold),Bounds=new Rectangle(18,15,359,56)};
        conexion.AutoSize=false;conexion.Bounds=new Rectangle(22,75,350,48);
        tarjetaInicio.Controls.Add(titular);tarjetaInicio.Controls.Add(conexion);inicio.Controls.Add(tarjetaInicio);
        vincularInicio=Accion("Vincular PokéMMO    →",VincularJuego);
        colorInicio=Accion("Color y créditos    ›",()=>PaginaActual(1));
        foreach(var boton in new[]{vincularInicio,colorInicio}){
            boton.AutoSize=false;boton.Size=new Size(398,42);
            boton.Margin=new Padding(2,0,0,8);boton.TextAlign=ContentAlignment.MiddleLeft;
            boton.Padding=new Padding(15,0,12,0);inicio.Controls.Add(boton);
        }
        vincularInicio.Font=new Font("Segoe UI",10,FontStyle.Bold);
        colores.SelectedIndexChanged+=(s,e)=>PintarInterfaz();
        PaginaActual(0);
        MaximizeBox=false;
        EventHandler redondear=(s,e)=>{
            if(Width<=20||Height<=20)return;
            using(var path=PanelJuego.Bordes(Width,Height,18)){
                var anterior=Region;Region=new Region(path);if(anterior!=null)anterior.Dispose();
            }
        };
        SizeChanged+=redondear;
        redondear(this,EventArgs.Empty);
    }
}

