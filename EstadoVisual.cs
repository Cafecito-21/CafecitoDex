using System;
using System.Drawing;

internal static class EstadoVisual {
    static int Categoria(Color c){
        int r=c.R,g=c.G,b=c.B;
        if(r>=192&&g>=192&&b>=182&&Math.Abs(r-g)<25&&Math.Abs(r-b)<32)return 1;
        if(b>=172&&g>=148&&b-r>=31&&g-r>=22)return 2;
        if(r>=177&&g>=130&&r-b>=59&&g-b>=37)return 3;
        if(r>=163&&r-g>=50&&r-b>=46)return 4;
        if(r>=137&&b>=143&&r-g>=30&&b-g>=34)return 5;
        return 0;
    }
    static readonly Point[] esquinas={new Point(1,1),new Point(6,1),new Point(1,6),new Point(6,6)};
    static readonly Point[] trazosZ={new Point(2,1),new Point(4,1),new Point(5,1),
        new Point(5,2),new Point(4,3),new Point(3,4),new Point(2,5),new Point(2,6),new Point(4,6)};
    static Color Muestra(Bitmap imagen,int x,int y,int lado,int i,int j){
        return imagen.GetPixel(x+Math.Min(lado-1,(2*i+1)*lado/16),y+Math.Min(lado-1,(2*j+1)*lado/16));
    }
    static int Puntuar(Bitmap imagen,int x,int y,int lado,int categoria){
        int esquinasCoinciden=0;
        foreach(var p in esquinas)if(Categoria(Muestra(imagen,x,y,lado,p.X,p.Y))==categoria)esquinasCoinciden++;
        if(esquinasCoinciden<3)return 0;
        int fondo=0,trazo=0;
        for(int j=0;j<8;j++)for(int i=0;i<8;i++){
            var c=Muestra(imagen,x,y,lado,i,j);
            if(Categoria(c)==categoria)fondo++;
            else if(i>=1&&i<=6&&j>=1&&j<=6&&Math.Max(c.R,Math.Max(c.G,c.B))<195)trazo++;
        }
        if(fondo<37||fondo>59||trazo<6)return 0;
        if(categoria==1){
            int z=0;
            foreach(var p in trazosZ){
                var c=Muestra(imagen,x,y,lado,p.X,p.Y);
                if(c.R<200&&Math.Abs(c.R-c.G)<25&&Math.Abs(c.R-c.B)<26)z++;
            }
            if(z<6)return 0;
        }
        // Los cuatro bordes deben separarse de la escena que está detrás del icono.
        int contorno=0;
        foreach(int k in new[]{2,4,6}){
            int d=(2*k+1)*lado/16;
            if(Categoria(imagen.GetPixel(x-1,y+d))!=categoria)contorno++;
            if(Categoria(imagen.GetPixel(x+lado,y+d))!=categoria)contorno++;
            if(Categoria(imagen.GetPixel(x+d,y-1))!=categoria)contorno++;
            if(Categoria(imagen.GetPixel(x+d,y+lado))!=categoria)contorno++;
        }
        return contorno>=8?contorno+esquinasCoinciden:0;
    }
    // 1: sueño o congelación. 2: parálisis, quemadura o veneno.
    internal static int? Leer(Bitmap imagen,Rectangle nombre){
        int alto=nombre.Height;
        if(alto<6||nombre.Left<5)return null;
        int mejor=0,estado=0;
        for(int lado=Math.Max(7,(int)(alto*.67));lado<=Math.Min(40,(int)(alto*1.3));lado++){
            int centro=nombre.Top+(alto-lado)/2, margen=Math.Max(2,alto/4);
            int limite=Math.Min(nombre.Left-lado-2,imagen.Width-lado-1);
            for(int x=Math.Max(1,nombre.Left-lado-alto);x<=limite;x++){
                for(int y=Math.Max(1,centro-margen);y<=Math.Min(imagen.Height-lado-1,centro+margen);y++){
                    var esquina=Muestra(imagen,x,y,lado,1,1);
                    int categoria=Categoria(esquina);
                    if(categoria==0)continue;
                    int puntos=Puntuar(imagen,x,y,lado,categoria);
                    if(puntos>mejor){mejor=puntos;estado=categoria<=2?1:2;}
                }
            }
        }
        return mejor>0?(int?)estado:null;
    }
}
