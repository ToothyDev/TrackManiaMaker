// Per replay of the dump (json/): the material the game recorded under each wheel -> matj/. Arguments: json matj <any replay> (reading one sets up GBX.NET) (decision 223)
using System.Text.Json; using GBX.NET; using GBX.NET.Engines.Game; using GBX.NET.Engines.Scene; using GBX.NET.LZO;
TrackManiaMaker.Core.Replays.ReplayReader.Read(args[2]);
int i=-1; bool first=true;
foreach (var j in Directory.GetFiles(args[0],"*.json").OrderBy(x=>x)) {
  using var doc=JsonDocument.Parse(File.ReadAllText(j)); var e=doc.RootElement;
  if (e.GetProperty("kind").GetString()!="replay") continue;
  var node=Gbx.ParseNode<CGameCtnReplayRecord>(e.GetProperty("file").GetString()!);
  var g=node.GetGhosts().First(); 
  var rows=new List<object[]>();
  foreach (var s in g.SampleData!.Samples) if (s is CSceneVehicleCar.Sample c) {
    if(first){first=false; foreach(var p in c.GetType().GetProperties()) if(p.Name.Contains("Mat")) Console.WriteLine(p.Name+" "+p.PropertyType+" "+p.GetValue(c));}
    rows.Add([s.Time.TotalSeconds, ""+c.FLGroundContactMaterial, ""+c.FRGroundContactMaterial, ""+c.RRGroundContactMaterial, ""+c.RLGroundContactMaterial]); }
  File.WriteAllText(Path.Combine(args[1],Path.GetFileName(j)),JsonSerializer.Serialize(rows)); i++;
}
Console.WriteLine(i+1);
