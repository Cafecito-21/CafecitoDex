using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;

internal sealed class HordaEv {
    internal string Region, Zona, Pokemon, Metodo, Nivel, Estaciones;
    internal int Cantidad, Min, Max, Exp;
    internal int[] Ev;
    internal bool[] Horas;
    internal double[] Peso;
    internal string[] Riesgos;
    internal double OrdenXp {get{return Cantidad * (double)Exp * (Min+Max)/2;}}
    internal bool Disponible(int hora,string estacion){
        return (hora<5||hora>7||Horas[hora-5]) &&
            (string.IsNullOrEmpty(estacion)||Estaciones=="Todo el año"||Estaciones.Split(',').Any(x=>x.Trim()==estacion));
    }
    internal bool Puro(int stat){return Ev[stat]>0&&Ev.Sum()==Ev[stat];}
    internal int Total(int stat){return Ev[stat]*Cantidad;}
}
internal sealed class CatalogoEvs {
    internal readonly HordaEv[] Datos;
    readonly Dictionary<string,string[][]> encuentrosNormales;
    internal CatalogoEvs(string ruta){
        var filas=new List<HordaEv>();
        if(File.Exists(ruta))foreach(var linea in File.ReadLines(ruta,Encoding.UTF8)){
            var c=linea.Split('\t');
            if(c.Length!=18)continue;
            int cantidad,min,max,xp;
            if(!int.TryParse(c[9],out cantidad)||!int.TryParse(c[10],out min)||!int.TryParse(c[11],out max)||!int.TryParse(c[12],out xp))continue;
            var ev=new[]{int.Parse(c[13]),int.Parse(c[14]),int.Parse(c[15]),int.Parse(c[16].Split(',')[0]),int.Parse(c[16].Split(',')[1]),int.Parse(c[16].Split(',')[2])};
            filas.Add(new HordaEv{Region=c[0],Zona=c[1],Pokemon=c[2],Metodo=c[3],Nivel=c[4],Estaciones=c[8],Cantidad=cantidad,Min=min,Max=max,Exp=xp,Ev=ev,Riesgos=c[17].Split(new[]{" · "},StringSplitOptions.RemoveEmptyEntries),Horas=c.Skip(5).Take(3).Select(s=>PesoDe(s)>0).ToArray(),Peso=c.Skip(5).Take(3).Select(PesoDe).ToArray()});
        }
        Datos=filas.ToArray();
        string rutas=Path.Combine(Path.GetDirectoryName(ruta)??"","rutas.tsv");
        encuentrosNormales=(File.Exists(rutas)?File.ReadLines(rutas,Encoding.UTF8):new string[0])
            .Select(l=>l.Split('\t')).Where(r=>r.Length==9&&new[]{"Surf","Hierba","Hierba oscura","Cueva","Interior","Buceo"}.Contains(r[3]))
            .GroupBy(r=>r[0]+"\t"+r[1]+"\t"+r[3]).ToDictionary(g=>g.Key,g=>g.ToArray());
    }
    bool Normal95(HordaEv h,int col,string estacion){
        string[][] filas;
        if(!encuentrosNormales.TryGetValue(h.Region+"\t"+h.Zona+"\t"+h.Metodo,out filas))return false;
        var grupos=filas.Where(row=>(row[8]=="Todo el año"||row[8].Split(',').Any(s=>s.Trim()==estacion))
                &&PesoDe(row[5+col])>0)
            .GroupBy(row=>row[2]+"\t"+row[4]).Select(g=>g.Select(row=>PesoDe(row[5+col])).Distinct().ToArray()).ToArray();
        return grupos.All(g=>g.Length==1)&&Math.Abs(grupos.Sum(g=>g[0])-95)<=.06;
    }
    static double PesoDe(string v){
        double n;
        return double.TryParse(v.Trim().TrimEnd('%').Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)&&n>0?n:0;
    }
    static string ClaveGrupo(HordaEv h){return h.Zona+"\t"+h.Metodo;}
    static string ClaveHorda(HordaEv h){return h.Pokemon+"\t"+h.Nivel+"\t"+h.Cantidad;}
    internal OpcionHorda[] Opciones(string region,int stat,int hora,string estacion,bool porProbabilidad=false){
        var candidatas=Buscar(region,stat,hora,estacion);
        if(hora<5||hora>7||string.IsNullOrEmpty(estacion))
            return candidatas.Select(h=>new OpcionHorda(h,null,new string[0])).ToArray();
        int col=hora-5;
        var disponibles=Datos.Where(h=>h.Region==region&&h.Disponible(hora,estacion))
            .GroupBy(ClaveGrupo).ToDictionary(g=>g.Key,g=>g.GroupBy(ClaveHorda).ToArray());
        var opciones=new List<OpcionHorda>();
        foreach(var h in candidatas){
            var grupo=disponibles[ClaveGrupo(h)];
            bool consistente=grupo.All(f=>f.Select(x=>x.Peso[col]).Distinct().Count()==1);
            double suma=grupo.Sum(f=>f.First().Peso[col]);
            bool tablaCompleta=h.Metodo=="Dulce Aroma"?Math.Abs(100-suma)<=.03:
                Math.Abs(5-suma)<=.03&&Normal95(h,col,estacion);
            double? chance=consistente&&tablaCompleta?100*h.Peso[col]/suma:(double?)null;
            string[] otros=grupo.Select(x=>x.First()).Where(x=>ClaveHorda(x)!=ClaveHorda(h))
                .GroupBy(x=>x.Pokemon).Select(g=>g.Key+(chance.HasValue?" "+OpcionHorda.Formato(100*g.Sum(x=>x.Peso[col])/suma):""))
                .OrderBy(x=>x,StringComparer.CurrentCultureIgnoreCase).ToArray();
            opciones.Add(new OpcionHorda(h,chance,otros));
        }
        var ordenadas=porProbabilidad
            ?opciones.OrderByDescending(x=>x.Probabilidad??-1).ThenByDescending(x=>x.Horda.OrdenXp)
            :opciones.OrderByDescending(x=>x.Horda.OrdenXp).ThenByDescending(x=>x.Probabilidad??-1);
        return ordenadas.ThenBy(x=>x.Horda.Zona).ToArray();
    }
    internal HordaEv[] Buscar(string region,int stat,int hora,string estacion){
        if(stat<0||stat>5||string.IsNullOrEmpty(region))return new HordaEv[0];
        return Datos.Where(x=>x.Cantidad==5&&x.Region==region&&x.Disponible(hora,estacion)&&x.Puro(stat)
                &&x.Total(stat)==10)
            .OrderByDescending(x=>x.Total(stat)).ThenByDescending(x=>x.OrdenXp).ThenBy(x=>x.Zona)
            .GroupBy(x=>x.Zona+"\t"+x.Pokemon+"\t"+x.Metodo+"\t"+x.Nivel).Select(g=>g.First()).ToArray();
    }
}
internal sealed partial class PanelJuego {
    readonly CatalogoEvs catalogoEv=new CatalogoEvs(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"hordas-ev.tsv"));
    static readonly string[] EstadisticasEv={"PS","Ataque","Defensa","At. Esp.","Def. Esp.","Velocidad"};
    bool modoEvs, evPorProbabilidad;
    string regionEvs="",estacionEvs;
    bool regionEvManual;
    static readonly string[] RegionesEv={"Kanto","Johto","Hoenn","Sinnoh","Teselia"};
    Rectangle BotonRegionEv(int i){
        int ancho=(Width-20)/RegionesEv.Length;
        return new Rectangle(10+i*ancho,89,ancho-3,23);
    }
    void ElegirRegionEv(int indice){
        regionEvManual=true;regionEvs=RegionesEv[indice];
        horaEvs=-1;estacionEvs=null;
        especieEvs=null;ActualizarEvs();
    }
    int horaEvs=-1,estadisticaEv=5,indiceEvs;
    const int InicioEvs=117;
    OpcionHorda[] opcionesEvs=new OpcionHorda[0], ubicacionesEvs=new OpcionHorda[0];
    string especieEvs;
    Dictionary<string,OpcionHorda[]> gruposEvs=new Dictionary<string,OpcionHorda[]>(StringComparer.OrdinalIgnoreCase);
    HordaEv[] listaEvs=new HordaEv[0];
    const int MaxPokemonPagina=4;
    int CupoEvs{get{
        // Keep page size stable when switching to a page with fewer or shorter cards.
        int maximo=especieEvs==null?MaxPokemonPagina:6;
        if(opcionesEvs.Length==0)return 1;
        int altos=opcionesEvs.Select(o=>AltoTarjetaEv(o)).Max();
        int caben=Math.Max(1,(altoDisponible-InicioEvs-22)/altos);
        return Math.Min(maximo,caben);
    }}
    Rectangle BotonEvs{get{int derecha=Width<250?Width-58:Width-61-EspacioReiniciar;return new Rectangle(derecha-32,5,32,24);}}
    Rectangle CeldaEv(int i){int ancho=Math.Max(1,(Width-20)/6);return new Rectangle(10+i*ancho,62,Math.Max(1,ancho-3),23);}
    Rectangle BotonOrdenEv(bool probabilidad){
        int ancho=Math.Min(137,Math.Max(65,(Width-26)/2));
        return new Rectangle(probabilidad?15+ancho:10,89,ancho,23);
    }
    bool CondicionesPendientesEv {get{return horaEvs<0||estacionEvs==null;}}
    int AltoTarjetaEv(OpcionHorda opcion){
        int h=61+(opcion.Horda.Riesgos.Length>0?16:0);
        if(especieEvs!=null){
            if(CondicionesPendientesEv)h+=16;
            if(opcion.Alternativas.Length>0)h+=16;
        }
        return h;
    }
    int AltoPanelEv(){
        return InicioEvs+(opcionesEvs.Length==0?25:opcionesEvs.Skip(indiceEvs).Take(CupoEvs).Select(o=>AltoTarjetaEv(o)).Sum())+22;
    }
    void OrdenEvs(bool probabilidad){
        if(evPorProbabilidad==probabilidad)return;
        evPorProbabilidad=probabilidad;ActualizarEvs();
    }
    Rectangle BotonVolverEspecies{get{return new Rectangle(10,89,Math.Min(114,Width-20),23);}}
    int FilaEvEnPunto(Point punto){
        if(punto.X<10||punto.X>=Width-12||punto.Y<InicioEvs||punto.Y>=Height-22)return -1;
        int borde=InicioEvs;
        for(int i=indiceEvs;i<Math.Min(opcionesEvs.Length,indiceEvs+CupoEvs);i++){
            borde+=AltoTarjetaEv(opcionesEvs[i]);
            if(punto.Y<borde)return i;
        }
        return -1;
    }
    void ElegirEspecieEv(string nombre){
        especieEvs=nombre;
        RefrescarListaEvs();
    }
    void RefrescarListaEvs(bool conservarPosicion=false){
        var anterior=conservarPosicion&&indiceEvs<opcionesEvs.Length?opcionesEvs[indiceEvs].Horda:null;
        OpcionHorda[] detalle;
        if(especieEvs!=null){
            opcionesEvs=gruposEvs.TryGetValue(especieEvs,out detalle)?detalle:new OpcionHorda[0];
        }else{
            opcionesEvs=ubicacionesEvs.GroupBy(x=>x.Horda.Pokemon,StringComparer.OrdinalIgnoreCase)
                .Select(g=>g.First()).ToArray();
        }
        listaEvs=opcionesEvs.Select(x=>x.Horda).ToArray();
        int indicePrevio=indiceEvs;
        indiceEvs=0;
        if(conservarPosicion&&opcionesEvs.Length>0){
            int ancla=anterior==null?-1:Array.FindIndex(opcionesEvs,x=>x.Horda.Pokemon==anterior.Pokemon&&
                (especieEvs==null||x.Horda.Zona==anterior.Zona&&x.Horda.Metodo==anterior.Metodo));
            int deseado=ancla>=0?ancla:Math.Min(indicePrevio,opcionesEvs.Length-1);
            indiceEvs=especieEvs==null?(deseado/CupoEvs)*CupoEvs:Math.Min(deseado,Math.Max(0,opcionesEvs.Length-CupoEvs));
        }
        if(!marco.IsEmpty&&Visible)Anclar(marco,zonasProtegidas);
        Invalidate();
    }
    internal void ContextoEvs(string region,int hora,string estacion){
        region=region??"";
        if(region.Length==0&&regionEvManual||modoEvs&&region.Length==0&&regionEvs.Length>0)return;
        bool eraManual=regionEvManual;
        regionEvManual=false;
        if(region==regionEvs&&hora==horaEvs&&estacion==estacionEvs){if(eraManual)Invalidate();return;}
        regionEvs=region;horaEvs=hora;estacionEvs=estacion;
        if(modoEvs)ActualizarEvs(true);
    }
    void ActualizarEvs(bool conservarPosicion=false){
        ubicacionesEvs=catalogoEv.Opciones(regionEvs,estadisticaEv,horaEvs,estacionEvs,evPorProbabilidad);
        gruposEvs=ubicacionesEvs.GroupBy(x=>x.Horda.Pokemon,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.ToArray(),StringComparer.OrdinalIgnoreCase);
        RefrescarListaEvs(conservarPosicion);
    }
    void AbrirEvs(){
        modoEvs=!modoEvs;
        if(modoEvs){evPorProbabilidad=true;especieEvs=null;}
        tipoAbierto=null;detalleEvento=null;compacto=false;
        ActualizarEvs();
    }
    Rectangle BotonPaginaEv(bool adelante){return new Rectangle(adelante?228:145,Height-22,14,20);}
    void MoverEvs(int salto){
        int cupo=CupoEvs;
        if(especieEvs==null){
            int ultima=Math.Max(0,(listaEvs.Length-1)/cupo);
            indiceEvs=Math.Max(0,Math.Min(ultima,indiceEvs/cupo+Math.Sign(salto)))*cupo;
        }else
            indiceEvs=Math.Max(0,Math.Min(Math.Max(0,listaEvs.Length-cupo),indiceEvs+salto));
        if(!marco.IsEmpty&&Visible)Anclar(marco,zonasProtegidas);
        Invalidate();
    }
    internal bool ProbarRegionEvManual(){
        var juego=new Rectangle(0,0,1000,920);
        Anclar(juego);UbicacionCubierta();AbrirEvs();
        var b=BotonRegionEv(1);
        OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,b.X+3,b.Y+3,0));
        if(!regionEvManual||regionEvs!="Johto"||!CondicionesPendientesEv||listaEvs.Length==0)return false;
        ContextoEvs("",-1,null);
        if(!regionEvManual||regionEvs!="Johto")return false;
        ContextoEvs("Sinnoh",7,"Invierno");
        return !regionEvManual&&regionEvs=="Sinnoh"&&!CondicionesPendientesEv&&listaEvs.Length>0;
    }
    void DibujarEvs(Graphics g,Color acento,Color texto){
        string hora=horaEvs==5?"Mañana":horaEvs==6?"Día":horaEvs==7?"Noche":null;
        string contexto=string.IsNullOrEmpty(regionEvs)?Idioma.T("Esperando región de PokéMMO"):
            Idioma.T(regionEvs)+(estacionEvs==null?"":" · "+Idioma.T(estacionEvs))+(hora==null?"":" · "+Idioma.T(hora));
        if(regionEvManual)contexto=Idioma.T(regionEvs)+" · "+Idioma.T("Región manual");
        else if(regionEvs.Length==0&&rotuloCubierto)contexto=Idioma.T("Rótulo de ubicación cubierto");
        Texto(g,contexto,tituloCorto,texto,new Rectangle(12,33,Width-24,25));
        for(int i=0;i<6;i++){
            var b=CeldaEv(i);
            using(var tinta=new SolidBrush(Color.FromArgb(estadisticaEv==i?78:30,acento)))g.FillRectangle(tinta,b);
            string nombre=EstadisticasEv[i];
            if(i==5&&System.Windows.Forms.TextRenderer.MeasureText(g,Idioma.T(nombre),marca).Width>b.Width-3)nombre="Vel.";
            Texto(g,nombre,marca,estadisticaEv==i?texto:acento,new Rectangle(b.X+3,b.Y,b.Width-5,b.Height));
        }
        
        if(regionEvs.Length==0){
            for(int i=0;i<RegionesEv.Length;i++){
                var b=BotonRegionEv(i);
                using(var tinta=new SolidBrush(Color.FromArgb(48,acento)))g.FillRectangle(tinta,b);
                Texto(g,RegionesEv[i],marca,texto,new Rectangle(b.X+4,b.Y,b.Width-6,b.Height));
            }
        }else if(especieEvs!=null){
            var volver=BotonVolverEspecies;
            using(var tinta=new SolidBrush(Color.FromArgb(30,acento)))g.FillRectangle(tinta,volver);
            Texto(g,"‹ Pokémon",marca,acento,new Rectangle(volver.X+4,volver.Y,volver.Width-6,volver.Height));
            Texto(g,especieEvs+" · "+Idioma.T("Rutas de entrenamiento"),marca,texto,new Rectangle(volver.Right+7,89,Width-volver.Right-19,23));
        }else if(regionEvs.Length>0){
            foreach(bool probabilidad in new[]{false,true}){
                var boton=BotonOrdenEv(probabilidad);
                using(var tinta=new SolidBrush(Color.FromArgb(evPorProbabilidad==probabilidad?77:26,acento)))
                    g.FillRectangle(tinta,boton);
                Texto(g,probabilidad?"% primero":"Más EXP",marca,evPorProbabilidad==probabilidad?texto:acento,
                    new Rectangle(boton.X+5,boton.Y,boton.Width-8,boton.Height));
            }
        }
        if(listaEvs.Length==0||indiceEvs>=opcionesEvs.Length||Height<InicioEvs+AltoTarjetaEv(opcionesEvs[indiceEvs])+22){
            Texto(g,regionEvs.Length==0?"Elige una región o destapa el rótulo del juego.":
                listaEvs.Length==0?"No hay hordas x5 de 10 EVs para estas condiciones.":"Mueve el panel hacia arriba para ver las hordas.",
                letra,acento,new Rectangle(12,InicioEvs,Width-24,22));return;
        }
        int y=InicioEvs, pos=indiceEvs;
        foreach(var opcion in opcionesEvs.Skip(indiceEvs).Take(CupoEvs)){
            var h=opcion.Horda;
            int alto=AltoTarjetaEv(opcion);
            using(var fondo=new SolidBrush(Color.FromArgb(22,acento)))g.FillRectangle(fondo,10,y,Width-22,alto-4);
            DibujarPokemonRuta(g,h.Pokemon,new Rectangle(12,y+8,42,43));
            string rango=(++pos)+". ";
            string lugar=h.Zona.Length>0&&h.Zona.All(char.IsDigit)?Idioma.T("Ruta")+" "+h.Zona:h.Zona;
            string xp=h.Total(estadisticaEv)+" EVs";
            string prob=opcion.Probabilidad.HasValue?"≈"+OpcionHorda.Formato(opcion.Probabilidad.Value):Idioma.T("Sin dato");
            Texto(g,rango+(especieEvs==null?h.Pokemon+" ×"+h.Cantidad:lugar),tituloCorto,texto,new Rectangle(57,y+2,Math.Max(1,Width-207),20));
            Texto(g,xp,marca,Color.PaleGreen,new Rectangle(Width-145,y+2,65,19),true);
            var colorProb=opcion.Probabilidad.HasValue&&opcion.Probabilidad.Value>=99.99?Color.PaleGreen:acento;
            Texto(g,prob,marca,colorProb,new Rectangle(Width-77,y+2,59,19),true);
            string trazo=especieEvs==null?lugar+" · "+Idioma.T(h.Metodo):Idioma.T(h.Metodo)+" · ×"+h.Cantidad;
            Texto(g,trazo,letra,acento,new Rectangle(57,y+22,Width-74,17));
            Texto(g,Idioma.T("Nivel")+" "+h.Nivel,letra,texto,new Rectangle(57,y+39,Width-74,17));
            if(especieEvs==null){
                var cuenta=gruposEvs[h.Pokemon].Length;
                Texto(g,Idioma.T("Ver rutas")+" ("+cuenta+")  ›",marca,acento,new Rectangle(160,y+39,Math.Max(1,Width-179),17),true);
            }
            int detalle=y+56;
            if(h.Riesgos.Length>0){
                Texto(g,Idioma.T("Posible riesgo:")+" "+string.Join(", ",h.Riesgos.Select(Idioma.T)),marca,ColourRiesgo,
                    new Rectangle(57,detalle,Width-74,16));
                detalle+=16;
            }
            if(especieEvs!=null&&CondicionesPendientesEv){
                string nota=Idioma.T(h.Estaciones);
                if(h.Horas.Any(a=>!a))nota+=" · "+string.Join("/",new[]{"Mañana","Día","Noche"}.Where((r,i)=>h.Horas[i]).Select(Idioma.T));
                Texto(g,nota,marca,acento,new Rectangle(57,detalle,Width-74,16));detalle+=16;
            }
            if(especieEvs!=null&&opcion.Alternativas.Length>0)
                Texto(g,Idioma.T("También:")+" "+string.Join(" / ",opcion.Alternativas),letra,
                    acento,new Rectangle(57,detalle,Width-74,16));
            y+=alto;
        }
        string orden=horaEvs<0||estacionEvs==null?"Horario o estación sin confirmar":"Prob. con Dulce Aroma";
        if(Width>=300)Texto(g,orden,marca,acento,new Rectangle(253,Height-21,Width-265,18),true);
        if(listaEvs.Length>CupoEvs){
            Texto(g,"‹",tituloCorto,indiceEvs>0?texto:acento,BotonPaginaEv(false));
            Texto(g,"›",tituloCorto,indiceEvs+CupoEvs<listaEvs.Length?texto:acento,BotonPaginaEv(true));
            Texto(g,(indiceEvs+1)+"–"+Math.Min(listaEvs.Length,indiceEvs+CupoEvs)+"/"+listaEvs.Length,marca,acento,new Rectangle(160,Height-21,65,18));
        }
    }
    internal bool PruebaEvs(){
        var w=catalogoEv.Buscar("Teselia",5,7,"Invierno");
        var v=catalogoEv.Buscar("Teselia",5,7,"Verano");
        int rapido=Array.FindIndex(w,h=>h.Zona=="11"&&h.Pokemon=="Basculin"&&h.Cantidad==5&&h.Metodo=="Surf");
        int bajo=Array.FindIndex(w,h=>h.Zona=="1"&&h.Pokemon=="Basculin"&&h.Cantidad==5&&h.Metodo=="Surf");
        if(rapido<0||bajo<0||rapido>=bajo||v.Any(h=>h.Zona=="11"&&h.Pokemon=="Basculin"&&h.Metodo=="Surf")
            ||!v.Any(h=>h.Zona=="11"&&h.Pokemon=="Floatzel"&&h.Metodo=="Surf")
            ||!w[rapido].Riesgos.Contains("Sacrificio")||w[bajo].Riesgos.Contains("Sacrificio")
            ||catalogoEv.Datos.Any(h=>h.Pokemon=="Delibird"&&h.Riesgos.Contains("Mismo Destino"))
            ||catalogoEv.Buscar("Sinnoh",0,6,"Invierno").Length==0
            ||!new[]{"Kanto","Johto","Hoenn","Sinnoh","Teselia"}.All(reg=>Enumerable.Range(0,6).Any(i=>catalogoEv.Buscar(reg,i,-1,null).Length>0))
            ||catalogoEv.Buscar("",5,-1,null).Length!=0)return false;
        foreach(string r in new[]{"Kanto","Johto","Hoenn","Sinnoh","Teselia"})
        foreach(string season in new[]{"Primavera","Verano","Otoño","Invierno"})
        foreach(int clock in new[]{5,6,7})
        for(int stat=0;stat<6;stat++){
            var filas=catalogoEv.Buscar(r,stat,clock,season);
            if(filas.Any(h=>h.Cantidad!=5||h.Total(stat)!=10||!h.Disponible(clock,season))||
                !filas.SequenceEqual(filas.OrderByDescending(h=>h.OrdenXp)))return false;
        }
        var verano=catalogoEv.Opciones("Teselia",5,7,"Verano",false);
        var invierno=catalogoEv.Opciones("Teselia",5,7,"Invierno",false);
        var primavera=catalogoEv.Opciones("Teselia",5,7,"Primavera",false);
        const double tolerancia=.01;
        if(!invierno.Any(x=>x.Horda.Zona=="11"&&x.Horda.Pokemon=="Basculin"&&Math.Abs((x.Probabilidad??0)-100)<tolerancia)
           ||!verano.Any(x=>x.Horda.Zona=="11"&&x.Horda.Pokemon=="Floatzel"&&Math.Abs((x.Probabilidad??0)-100)<tolerancia)
           ||!primavera.Any(x=>x.Horda.Zona=="11"&&x.Horda.Pokemon=="Basculin"&&Math.Abs((x.Probabilidad??0)-50)<tolerancia&&x.Alternativas.Any(y=>y.Contains("Floatzel")))
           ||catalogoEv.Opciones("Teselia",5,-1,"Invierno",false).Any(x=>x.Probabilidad.HasValue))return false;
        var teseliaPs=catalogoEv.Opciones("Teselia",0,7,"Invierno");
        var teseliaChance=catalogoEv.Opciones("Teselia",0,7,"Invierno",true);
        if(!teseliaPs.Any(o=>o.Horda.Zona=="8"&&o.Horda.Pokemon=="Stunfisk"&&Math.Abs((o.Probabilidad??0)-50)<tolerancia&&o.Alternativas.Any(y=>y.Contains("Seel")))
            ||!teseliaPs.SequenceEqual(teseliaPs.OrderByDescending(o=>o.Horda.OrdenXp))
            ||!teseliaChance.SequenceEqual(teseliaChance.OrderByDescending(o=>o.Probabilidad??-1)))return false;
        var ps=catalogoEv.Buscar("Teselia",0,7,"Invierno");
        if(!ps.Any(h=>h.Pokemon=="Marill"&&h.Total(0)==10)||ps.Any(h=>h.Cantidad!=5||h.Total(0)!=10)
            ||catalogoEv.Buscar("Hoenn",0,7,"Invierno").Any(h=>h.Pokemon=="Azumarill"))return false;
        Anclar(new Rectangle(0,0,1000,720));
        ContextoEvs("Hoenn",7,"Invierno");AbrirEvs();
        var boton=CeldaEv(0);OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,boton.X+3,boton.Y+3,0));
        if(estadisticaEv!=0||!evPorProbabilidad||listaEvs.Any(h=>h.Total(0)!=10)||
            !opcionesEvs.SequenceEqual(opcionesEvs.OrderByDescending(h=>h.Probabilidad??-1)))return false;
        var filtro=BotonOrdenEv(false);
        OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,filtro.X+3,filtro.Y+3,0));
        if(evPorProbabilidad||listaEvs.Any(h=>h.Cantidad!=5||h.Total(0)!=10)||
            !listaEvs.SequenceEqual(listaEvs.OrderByDescending(h=>h.OrdenXp)))return false;
        if(listaEvs.Length!=listaEvs.Select(h=>h.Pokemon).Distinct(StringComparer.OrdinalIgnoreCase).Count())return false;
        if(CupoEvs!=MaxPokemonPagina||listaEvs.Length<=MaxPokemonPagina||
            FilaEvEnPunto(new Point(65,InicioEvs+opcionesEvs.Take(MaxPokemonPagina).Select(o=>AltoTarjetaEv(o)).Sum()+1))!=-1)return false;
        var primeraPagina=listaEvs.Take(CupoEvs).ToArray();
        MoverEvs(CupoEvs);
        if(indiceEvs!=MaxPokemonPagina||primeraPagina.Intersect(listaEvs.Skip(indiceEvs).Take(CupoEvs)).Any())return false;
        MoverEvs(-CupoEvs);
        if(indiceEvs!=0||!gruposEvs.ContainsKey("Marill")||gruposEvs["Marill"].Length<2)return false;
        indiceEvs=Array.FindIndex(listaEvs,h=>h.Pokemon=="Marill");
        OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,65,InicioEvs+10,0));
        if(especieEvs!="Marill"||listaEvs.Length<2||listaEvs.Any(h=>h.Pokemon!="Marill"||h.Cantidad!=5))return false;
        using(var img=new Bitmap(Width,Height))DrawToBitmap(img,ClientRectangle);
        var atras=BotonVolverEspecies;
        OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,atras.X+3,atras.Y+3,0));
        if(especieEvs!=null)return false;
        AbrirEvs();Hide();return true;
    }
}
