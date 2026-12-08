using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Globalization;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace RhythmHunter.FightDemoEditor
{
    // Prevent shipping a companion with different authored loop/tempo/section boundaries.
    public sealed class FightMusicBankGuard : IPreprocessBuildWithReport
    {
        public int callbackOrder => -100;
        public void OnPreprocessBuild(BuildReport report) => Validate();
        public static void Validate()
        {
            const string original="ProjectFMOD/FightSceneTest/Metadata/Event/{6eee4bf1-1dfb-4dbe-a009-827539738fb6}.xml";
            const string companion="ProjectFMOD/ComboMusicV2/Metadata/Event/{fcf3ae75-47fb-50e1-9ae4-5575af308a93}.xml";
            if(!File.Exists("Assets/FightDemo/Resources/ComboMusicV2Bank.bytes")) throw new BuildFailedException("Missing V2 music bank");
            var a=XDocument.Load(original);var b=XDocument.Load(companion);
            string Value(XElement property)
            {
                string value=property.Element("value")?.Value ?? "";
                return (string)property.Attribute("name")+"="+(double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)?n.ToString("R",CultureInfo.InvariantCulture):value);
            }
            string Signature(XDocument doc,string kind) => string.Join("|",doc.Descendants("object")
                .Where(o=>(string)o.Attribute("class")==kind)
                .Select(o=>string.Join(";",o.Elements("property").Select(Value).OrderBy(v=>v,StringComparer.Ordinal)))
                .OrderBy(v=>v,StringComparer.Ordinal));
            foreach(string kind in new[]{"TempoMarker","NamedMarker","LoopRegion","ParameterCondition"})
                if(Signature(a,kind)!=Signature(b,kind)) throw new BuildFailedException("Original/V2 music authoring mismatch: "+kind+". Synchronize and rebuild the isolated V2 bank.");
            string sound=Signature(a,"SingleSound");
            foreach(var source in b.Descendants("object").Where(o=>(string)o.Attribute("class")=="SingleSound"))
                if(string.Join(";",source.Elements("property").Select(Value).OrderBy(v=>v,StringComparer.Ordinal))!=sound)
                    throw new BuildFailedException("V2 source timeline length/offset differs from original");
        }
    }
}
