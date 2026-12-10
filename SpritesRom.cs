using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

internal static class SpritesRom {
    // Members of the item graphics archive in Pokémon Black and White.
    static readonly Dictionary<int,int[]> Miembros=new Dictionary<int,int[]> {
        {2,new[]{4,5}},{3,new[]{6,7}},{4,new[]{8,9}},{5,new[]{10,11}},
        {6,new[]{12,13}},{7,new[]{14,15}},{8,new[]{16,17}},{9,new[]{18,19}},{10,new[]{20,19}},
        {11,new[]{21,22}},{12,new[]{23,22}},{13,new[]{663,664}},{14,new[]{665,666}},
        {15,new[]{667,668}},{16,new[]{669,670}},{492,new[]{723,724}},{493,new[]{717,718}},
        {494,new[]{715,716}},{495,new[]{721,722}},{496,new[]{727,728}},{497,new[]{725,726}},
        {498,new[]{719,720}},{576,new[]{969,970}}
    };
    static uint Entero(BinaryReader r,long offset){r.BaseStream.Position=offset;return r.ReadUInt32();}
    static ushort Corto(BinaryReader r,long offset){r.BaseStream.Position=offset;return r.ReadUInt16();}
    static string Texto(BinaryReader r,long offset,int longitud){
        r.BaseStream.Position=offset;return Encoding.ASCII.GetString(r.ReadBytes(longitud));
    }
    static int BuscarArchivo(BinaryReader r,long fnt,string[] pasos){
        int directorio=0;
        for(int nivel=0;nivel<pasos.Length;nivel++){
            long tabla=fnt+8*directorio;
            long cursor=fnt+Entero(r,tabla);
            int archivo=Corto(r,tabla+4);
            r.BaseStream.Position=cursor;
            bool encontrado=false;
            for(int entradas=0;entradas<4096;entradas++){
                byte marca=r.ReadByte();
                if(marca==0)break;
                string nombre=Encoding.ASCII.GetString(r.ReadBytes(marca&127));
                if((marca&128)!=0){
                    int hijo=r.ReadUInt16()&4095;
                    if(nombre==pasos[nivel]&&nivel<pasos.Length-1){directorio=hijo;encontrado=true;break;}
                }else{
                    if(nombre==pasos[nivel]&&nivel==pasos.Length-1)return archivo;
                    archivo++;
                }
            }
            if(!encontrado)return -1;
        }
        return -1;
    }
    static byte[] LeerMiembro(BinaryReader r,long fat,long datos,long fin,int cantidad,int indice,string firma,int minimo){
        if(indice>=cantidad)throw new InvalidDataException();
        long inicio=datos+Entero(r,fat+12+indice*8), final=datos+Entero(r,fat+16+indice*8);
        if(final>fin||final-inicio<minimo||final-inicio>4096||Texto(r,inicio,4)!=firma)throw new InvalidDataException();
        r.BaseStream.Position=inicio;
        return r.ReadBytes((int)(final-inicio));
    }
    internal static Dictionary<int,Bitmap> Leer(string ruta){
        var sprites=new Dictionary<int,Bitmap>();
        try{
            using(var r=new BinaryReader(File.OpenRead(ruta))){
                string codigo=Texto(r,12,4);
                if(!codigo.StartsWith("IRB")&&!codigo.StartsWith("IRA"))return sprites;
                long fnt=Entero(r,0x40),fat=Entero(r,0x48);
                int archivo=BuscarArchivo(r,fnt,new[]{"a","0","2","5"});
                if(archivo<0)return sprites;
                long inicio=Entero(r,fat+archivo*8),fin=Entero(r,fat+archivo*8+4);
                if(fin>r.BaseStream.Length||fin-inicio<32||Texto(r,inicio,4)!="NARC")return sprites;
                long tabla=inicio+16, nombres=tabla+Entero(r,tabla+4), datos=nombres+Entero(r,nombres+4)+8;
                int cantidad=Corto(r,tabla+8);
                foreach(var item in Miembros){
                    byte[] pixeles=LeerMiembro(r,tabla,datos,fin,cantidad,item.Value[0],"RGCN",560);
                    byte[] paleta=LeerMiembro(r,tabla,datos,fin,cantidad,item.Value[1],"RLCN",72);
                    var mapa=new Bitmap(32,32);
                    for(int y=0;y<32;y++)for(int x=0;x<32;x++){
                        int pos=48+((y/8)*4+x/8)*32+(y%8)*4+(x%8)/2;
                        int tono=(pixeles[pos]>>((x%2)*4))&15;
                        if(tono==0)continue;
                        int rgb=paleta[40+2*tono]|paleta[41+2*tono]<<8;
                        mapa.SetPixel(x,y,Color.FromArgb((rgb&31)*255/31,(rgb>>5&31)*255/31,(rgb>>10&31)*255/31));
                    }
                    sprites.Add(item.Key,mapa);
                }
            }
        }catch(IOException){foreach(var sprite in sprites.Values)sprite.Dispose();sprites.Clear();}
         catch(UnauthorizedAccessException){}
        return sprites;
    }
}
