using System;
using WorldFoundation;
class NavigationTests
{
 static int count;static void Check(bool b,string s){if(!b)throw new Exception(s);count++;Console.WriteLine("PASS "+s);}
 static void Block(NavigationGrid g,int cell){g.Edges[cell]=0;for(int i=0;i<g.Count;i++)for(int d=0;d<8;d++)if(g.Neighbor(i,d)==cell||d>=4&&(i+NavigationGrid.DX[d]==cell||i+NavigationGrid.DZ[d]*g.Width==cell))g.Edges[i]&=(byte)~(1<<d);}
 static void Main()
 {
  var g=NavigationGrid.Open(12,12,1,0,0);for(int z=0;z<10;z++)Block(g,5+z*12);var nav=new CrowdNavigation(g,1);var s=new[]{new SurvivorState{X=2,Z=2}};double distance=0;bool arrived=false;
  for(int n=0;n<1000&&!arrived;n++){double x=s[0].X,z=s[0].Z;arrived=nav.Move(0,g.Cell(9,2),2,.1,s);distance+=Math.Sqrt(Math.Pow(s[0].X-x,2)+Math.Pow(s[0].Z-z,2));Check(g.ValidCell(g.Cell(s[0].X,s[0].Z)),"position stays on walkable cells");}
  Check(arrived&&distance>18,"route detours around wall instead of crossing it");
  g=NavigationGrid.Open(12,12,1,0,0);nav=new CrowdNavigation(g,2);s=new[]{new SurvivorState{X=2,Z=5},new SurvivorState{X=9,Z=5}};bool first=false,second=false;double minimum=double.MaxValue;
  for(int n=0;n<2000&&!(first&&second);n++){first=nav.Move(0,g.Cell(9,5),2,.1,s);second=nav.Move(1,g.Cell(2,5),2,.1,s);minimum=Math.Min(minimum,Math.Sqrt(Math.Pow(s[0].X-s[1].X,2)+Math.Pow(s[0].Z-s[1].Z,2)));}
  Check(first&&second,"opposing agents exchange destinations using give-way");Check(minimum>=.82-1e-8,"crowd swept collision preserves body separation");
  nav=new CrowdNavigation(g,1);s=new[]{new SurvivorState{X=2,Z=2}};for(int n=0;n<8;n++)nav.Move(0,g.Cell(10,10),1,.1,s);var save=nav.Capture();var other=new CrowdNavigation(g,1);other.Restore(save);var copy=new[]{s[0].Copy()};for(int n=0;n<60;n++){nav.Move(0,g.Cell(10,10),1,.1,s);other.Move(0,g.Cell(10,10),1,.1,copy);}Check(s[0].X==copy[0].X&&s[0].Z==copy[0].Z,"mid-route restore is exact");
  for(int z=0;z<12;z++)Block(g,5+z*12);nav=new CrowdNavigation(g,1);s=new[]{new SurvivorState{X=2,Z=2}};Check(!nav.Move(0,g.Cell(10,2),1,.1,s)&&nav.Status(0)==NavigationStatus.Unreachable&&s[0].X==2,"disconnected destination is not teleported to");
  g=NavigationGrid.Open(12,12,1,0,0);nav=new CrowdNavigation(g,1);s=new[]{new SurvivorState{X=2,Z=2}};for(int n=0;n<10;n++)nav.Move(0,g.Cell(10,10),1,.1,s);long bytes=GC.GetAllocatedBytesForCurrentThread();for(int n=0;n<2000;n++)nav.Move(0,g.Cell(n%200<100?2:10,n%200<100?2:10),1,.1,s);Check(GC.GetAllocatedBytesForCurrentThread()==bytes,"movement and replanning allocate zero bytes after initialization");
  Console.WriteLine(count+" navigation checks passed.");
 }
}
