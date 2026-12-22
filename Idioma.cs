using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal static class Idioma {
    internal static int Actual;
    sealed class Etiqueta {internal string Original="";internal bool Editando;}
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control,Etiqueta> etiquetas=
        new System.Runtime.CompilerServices.ConditionalWeakTable<Control,Etiqueta>();
    static readonly Dictionary<string,string[]> claves=Cargar();
    static Dictionary<string,string[]> Cargar(){
        var d=new Dictionary<string,string[]>(StringComparer.Ordinal);
        string p=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"idiomas.tsv");
        if(File.Exists(p))foreach(var s in File.ReadLines(p,Encoding.UTF8)){
            var f=s.Split('\t');
            if(f.Length==3)d[f[0]]=new[]{f[1],f[2]};
        }
        return d;
    }
    internal static string T(string s){
        if(string.IsNullOrEmpty(s)||Actual<1||Actual>2)return s??"";
        string[] v;
        if(claves.TryGetValue(s,out v))return v[Actual-1];
        var palabras=s.Split(new[]{" · "},StringSplitOptions.None);
        if(palabras.Length>1){for(int i=0;i<palabras.Length;i++)palabras[i]=T(palabras[i]);return string.Join(" · ",palabras);}
        var lista=s.Split(new[]{", "},StringSplitOptions.None);
        if(lista.Length>1&&Array.TrueForAll(lista,p=>claves.ContainsKey(p)))return string.Join(", ",Array.ConvertAll(lista,T));
        var hallado=Regex.Match(s,@"^(.+?) (×\d+|\d+[A-Z]?(?:-.+)?)$");
        if(hallado.Success&&claves.TryGetValue(hallado.Groups[1].Value,out v))return v[Actual-1]+" "+hallado.Groups[2].Value;
        foreach(string inicio in new[]{"Pescando con la ","Inicio ≈ ","Visto a las ","Termina ≈ ","Terminó ≈ ","Hasta ","Ventana abierta hasta ","Falta "})
            if(s.StartsWith(inicio,StringComparison.Ordinal)&&claves.TryGetValue(inicio.TrimEnd(),out v))return v[Actual-1]+" "+T(s.Substring(inicio.Length));
        foreach(string fin in new[]{" condiciones de encuentro"," restantes"," más"})
            if(s.EndsWith(fin,StringComparison.Ordinal)&&claves.TryGetValue(fin.TrimStart(),out v))return s.Substring(0,s.Length-fin.Length)+" "+v[Actual-1];
        return s;
    }
    static void Pintar(Control c,Etiqueta e){
        if(e.Editando)return;
        e.Editando=true;try{c.Text=T(e.Original);}finally{e.Editando=false;}
    }
    internal static void Vincular(Control c){
        if(c is Label||c is ButtonBase||c is Form||c is TabPage){
            var e=etiquetas.GetValue(c,_=>new Etiqueta());e.Original=c.Text;
            c.TextChanged+=(s,a)=>{if(!e.Editando){e.Original=c.Text;Pintar(c,e);}};
            Pintar(c,e);
        }
        var cb=c as ComboBox;
        if(cb!=null&&cb.DropDownStyle==ComboBoxStyle.DropDownList){
            cb.DrawMode=DrawMode.OwnerDrawFixed;
            cb.DrawItem+=(s,e)=>{
                e.DrawBackground();
                if(e.Index>=0)TextRenderer.DrawText(e.Graphics,T(cb.GetItemText(cb.Items[e.Index])),
                    e.Font,e.Bounds,e.ForeColor,TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
                e.DrawFocusRectangle();
            };
        }
        var grid=c as DataGridView;
        if(grid!=null)foreach(DataGridViewColumn col in grid.Columns)col.HeaderText=T(col.Name);
        foreach(Control local in c.Controls)Vincular(local);
    }
    internal static void Refrescar(Control c){
        Etiqueta e;
        if(etiquetas.TryGetValue(c,out e))Pintar(c,e);
        var grid=c as DataGridView;
        if(grid!=null)foreach(DataGridViewColumn col in grid.Columns)col.HeaderText=T(col.Name);
        foreach(Control local in c.Controls)Refrescar(local);
        c.Invalidate();
    }
    internal static void Menus(ToolStripItemCollection items){
        foreach(ToolStripItem item in items){
            if(item.Tag==null)item.Tag=item.Text;
            item.Text=T(Convert.ToString(item.Tag));
            var submenu=item as ToolStripMenuItem;
            if(submenu!=null&&submenu.HasDropDownItems)Menus(submenu.DropDownItems);
        }
    }
    internal static void RefrescarPaneles(ContextMenuStrip[] menus){
        foreach(var menu in menus)if(menu!=null)Menus(menu.Items);
    }
}
