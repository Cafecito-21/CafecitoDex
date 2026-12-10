using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

internal sealed class BarraRival {
    internal readonly Rectangle Marco;
    internal readonly double PS;
    internal readonly bool TemaOscuro;
    internal BarraRival(Rectangle marco,double ps):this(marco,ps,false){}
    internal BarraRival(Rectangle marco,double ps,bool oscuro){Marco=marco;PS=ps;TemaOscuro=oscuro;}
}

internal static class BarrasRivales {
    static bool Gris(int p,int minimo,int maximo){
        int r=p>>16&255,g=p>>8&255,b=p&255;
        return r>=minimo&&r<=maximo&&Math.Abs(r-g)<=15&&Math.Abs(r-b)<=15;
    }
    static bool Lavanda(int p){
        int r=p>>16&255,g=p>>8&255,b=p&255;
        return r>=122&&g>=122&&b>=170&&b>=r+12&&b>=g+17&&Math.Abs(r-g)<=49;
    }
    static bool SombraLavanda(int p){
        return (p>>16&255)<=75&&(p>>8&255)<=75&&(p&255)<=98;
    }
    static bool Oscuro(int p,int maximo){return (p>>16&255)<=maximo&&(p>>8&255)<=maximo&&(p&255)<=maximo;}
    internal static BarraRival[] Leer(Bitmap banda,int anchoJuego,int altoJuego){
        int w=banda.Width,h=banda.Height;
        int[] pixeles=new int[w*h];
        var datos=banda.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(datos.Scan0,y*datos.Stride),pixeles,y*w,w);}
        finally{banda.UnlockBits(datos);}
        int escala=Math.Max(1,(int)Math.Round(altoJuego/1111.0));
        int saltoX=Math.Max(1,anchoJuego/950);
        int anchoMinimo=(int)(anchoJuego*.065),anchoMaximo=(int)(anchoJuego*.225);
        var barras=new List<BarraRival>();
        for(int y=10*escala;y<h-2*escala;y++){
            int inicio=-1,ultimo=-1;
            for(int x=0;x<w;x+=saltoX){
                // El borde inferior del HUD pasa de gris claro a medio y termina en un borde oscuro.
                bool borde=Gris(pixeles[y*w+x],178,242)&&Gris(pixeles[(y+escala)*w+x],74,137)&&
                    Gris(pixeles[(y+2*escala)*w+x],32,87);
                if(!borde&&Lavanda(pixeles[y*w+x]))
                    borde=SombraLavanda(pixeles[(y+escala)*w+x])&&SombraLavanda(pixeles[(y+2*escala)*w+x]);
                if(borde){
                    if(inicio<0)inicio=x;
                    ultimo=x;
                }
                if(inicio<0||x-ultimo<=3*saltoX&&x+saltoX<w)continue;
                int ancho=ultimo-inicio+saltoX;
                if(ancho>=anchoMinimo&&ancho<=anchoMaximo&&
                    !barras.Any(b=>Math.Abs(b.Marco.Top-y)<=5*escala&&Math.Abs(b.Marco.Left-inicio)<anchoMinimo/2)){
                    double margen=ancho>=anchoJuego*.182?.142:.082;
                    int izquierda=inicio+(int)Math.Round(ancho*margen);
                    int interior=Math.Max(1,ancho-2*(izquierda-inicio));
                    int lleno=0;
                    for(int fila=y-10*escala;fila<=y-2*escala;fila++){
                        int origen=izquierda;
                        // El antialias puede desplazar el primer píxel unos pocos puntos.
                        int limite=Math.Min(w,izquierda+Math.Max(4*escala,ancho/40));
                        int primer=Math.Max(inicio,izquierda-4*escala);
                        while(primer<limite&&!Lectura.ColorDePS(Color.FromArgb(pixeles[fila*w+primer]),true))primer++;
                        if(primer==limite)continue;
                        int fin=primer;
                        while(fin<Math.Min(w,origen+interior+5*escala)&&Lectura.ColorDePS(Color.FromArgb(pixeles[fila*w+fin]),true))fin++;
                        lleno=Math.Max(lleno,fin-primer);
                    }
                    barras.Add(new BarraRival(new Rectangle(inicio,y,ancho,1),lleno>=interior-2*escala?100:100.0*lleno/interior));
                }
                inicio=ultimo=-1;
            }
        }

        // Tema oscuro: el HUD tiene dos bordes casi negros, no una linea gris.
        // Requiere relleno de PS dentro de ambos bordes para no contar decoracion.
        if(!barras.Any(b=>b.PS>0))for(int y=8*escala;y<h-12*escala;y++){
            int inicio=-1,ultimo=-1;
            for(int x=0;x<w;x+=saltoX){
                bool borde=Oscuro(pixeles[(y-5*escala)*w+x],29)&&Oscuro(pixeles[(y+6*escala)*w+x],31)
                    &&Oscuro(pixeles[(y+11*escala)*w+x],55);
                if(borde){if(inicio<0)inicio=x;ultimo=x;}
                if(inicio<0||x-ultimo<=4*saltoX&&x+saltoX<w)continue;
                int ancho=ultimo-inicio+saltoX;
                if(ancho>=anchoJuego*.114&&ancho<=anchoJuego*.182){
                    int largo=0,origen=-1;
                    int desde=inicio+ancho*5/100, hasta=inicio+ancho*24/100;
                    for(int fila=y-2*escala;fila<=y+2*escala;fila++){
                        int a=desde;
                        while(a<hasta&&!Lectura.ColorDePS(Color.FromArgb(pixeles[fila*w+a]),true))a++;
                        if(a==hasta)continue;
                        int z=a;
                        while(z<ultimo&&Lectura.ColorDePS(Color.FromArgb(pixeles[fila*w+z]),true))z++;
                        if(z-a>largo){largo=z-a;origen=a;}
                    }
                    if(largo>=Math.Max(2,escala*2)){
                        int yMarco=y+9*escala;
                        int duplicada=barras.FindIndex(b=>Math.Abs(b.Marco.Top-yMarco)<=15*escala&&
                            b.Marco.Left<ultimo&&b.Marco.Right>inicio);
                        int capacidad=Math.Max(1,ultimo-origen-(int)(ancho*.035));
                        double ps=largo>=capacidad-3*escala?100:100.0*largo/capacidad;
                        var nueva=new BarraRival(new Rectangle(inicio,yMarco,ancho,1),ps,true);
                        if(duplicada<0)barras.Add(nueva);
                        else if(barras[duplicada].PS<=0)barras[duplicada]=nueva;
                    }
                }
                inicio=ultimo=-1;
            }
        }
        return barras.Where(b=>b.PS>0||!barras.Any(v=>v.PS>0&&
            Math.Abs(v.Marco.Top-b.Marco.Top)<=13*escala&&
            v.Marco.Left<b.Marco.Right&&b.Marco.Left<v.Marco.Right))
            .OrderBy(b=>b.Marco.Left).ThenBy(b=>b.Marco.Top).ToArray();
    }
}
