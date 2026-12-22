using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal sealed class OpcionHorda {
    internal readonly HordaEv Horda;
    internal readonly double? Probabilidad;
    internal readonly string[] Alternativas;
    internal OpcionHorda(HordaEv horda,double? probabilidad,string[] alternativas){
        Horda=horda;Probabilidad=probabilidad;Alternativas=alternativas;
    }
    internal static string Formato(double n){
        var cultura=CultureInfo.GetCultureInfo(Idioma.Actual==1?"en-US":Idioma.Actual==2?"pt-BR":"es-PE");
        return n.ToString("0.##",cultura)+"%";
    }
}

