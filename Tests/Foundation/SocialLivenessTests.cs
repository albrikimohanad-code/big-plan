using System;using System.Linq;using WorldFoundation;
class SocialLivenessTests {
 static int count;static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
 static WorldSettings Config(){var c=new WorldSettings();c.Villages.Add(new VillageDefinition{Id="v",MeanTemperature=22,DailyTemperatureSwing=0,Weather=new WeatherPercentages{Sunny=100,Cloudy=0,Rain=0,Storm=0,Fog=0}});return c;}
 static (WorldClockClimate,SurvivalSimulation) Create(int n=2,bool corridor=false){var w=new WorldClockClimate(Config());var t=new SurvivorTraits[n];var p=new SurvivorPlacement[n];for(int i=0;i<n;i++){t[i]=new SurvivorTraits{Id="p"+i,InitialFood=3,InitialWater=2,Sociability=100,Cooperation=100,Generosity=100,Secrecy=0};p[i]=new SurvivorPlacement{ProfileId=t[i].Id,HomeX=i*2,WaterX=20,FoodX=-20};}var h=new HabitatDefinition{VillageId="v",Navigation=NavigationGrid.Open(64,64),Placements=p,Resources=new[]{new ResourceSiteDefinition{Id="water",Kind=ResourceKind.Water,X=20,Z=0,Initial=20,Capacity=30,RenewalPerDay=0},new ResourceSiteDefinition{Id="food",Kind=ResourceKind.Food,X=-20,Z=0,Initial=20,Capacity=30,RenewalPerDay=0}}};if(corridor){var grid=h.Navigation;for(int c=0;c<grid.Count;c++)if(grid.Z(c)!=0)grid.Edges[c]=0;for(int c=0;c<grid.Count;c++)for(int d=0;d<8;d++)if((grid.Edges[c]&(1<<d))!=0&&!grid.ValidCell(grid.Neighbor(c,d)))grid.Edges[c]&=(byte)~(1<<d);h.Resources[0].DetectionMetres=14;}
 return(w,new SurvivalSimulation(w,new SurvivalRules{Social=new SocialRules{Enabled=true}},t,new[]{h}));}
 static void Advance(WorldClockClimate w,SurvivalSimulation s,double minutes){w.Advance(minutes);s.Update(true);}
 static void Main(){try{Run();}catch(Exception e){Console.Error.WriteLine(e.Message);Environment.Exit(1);}}
 static void Run(){
 var (w,s)=Create();var a=s.FindHabitat("v").Residents[0];var b=s.FindHabitat("v").Residents[1];var sa=s.SocialState("v").Agents[0];var sb=s.SocialState("v").Agents[1];a.Action=b.Action=SurvivalAction.Talking;sa.Partner=1;sb.Partner=0;sa.BusyUntil=sb.BusyUntil=w.Minutes+10;a.Thirst=90;
 Advance(w,s,1d/60);Check(a.Thirst<90&&a.Water<2,"Dangerous thirst interrupts a conversation and uses carried water");
 (w,s)=Create(1);a=s.FindHabitat("v").Residents[0];sa=s.SocialState("v").Agents[0];a.Action=SurvivalAction.Searching;a.Thirst=90;sa.DestinationX=25;sa.GoalDeadline=w.Minutes+10;Advance(w,s,1d/60);Check(a.Thirst<90&&a.Water<2,"A travelling actor drinks instead of dying with water in inventory");
 (w,s)=Create();Advance(w,s,30);Check(!s.SocialState("v").Journal.Any(e=>e.Sequence>0&&e.Kind==SocialEventKind.Asked),"Well supplied neighbours do not repeatedly ask identical survival questions");
 (w,s)=Create();a=s.FindHabitat("v").Residents[0];b=s.FindHabitat("v").Residents[1];sa=s.SocialState("v").Agents[0];a.X=19;b.X=17;a.Water=b.Water=0;a.Action=SurvivalAction.Gathering;sa.TargetResource=0;sa.BusyUntil=w.Minutes+8d/60;Advance(w,s,1);Check(a.Water>0,"A collector completes gathering despite a nearby sociable seeker");
 (w,s)=Create(1);a=s.FindHabitat("v").Residents[0];a.X=19;Advance(w,s,1);Check(Math.Abs(a.X-20)+Math.Abs(a.Z)>2,"A supplied actor clears resource access before resting");
 (w,s)=Create(1);a=s.FindHabitat("v").Residents[0];a.X=19;a.Water=0;s.SocialState("v").Stock[0]=0;Advance(w,s,10);Check(Math.Abs(a.X-20)+Math.Abs(a.Z)>5&&a.Action!=SurvivalAction.Gathering,"Depleted resource is abandoned in favour of exploration");
 (w,s)=Create(2,true);a=s.FindHabitat("v").Residents[0];b=s.FindHabitat("v").Residents[1];a.Water=0;b.X=10;b.Health=100;b.Action=SurvivalAction.Resting;b.Water=2;b.Food=3;sa=s.SocialState("v").Agents[0];var k=sa.Knowledge[0];k.Evidence=EvidenceKind.Witnessed;k.Confidence=100;k.Quantity=20;k.ObservedMinute=w.Minutes;k.Source=k.Origin=0;k.Revision=1;Advance(w,s,2);Check(sa.Knowledge[0].UnreachableUntil>w.Minutes&&a.Action!=SurvivalAction.ToWater,"Stalled resource route is abandoned and visible stock cannot erase its backoff");
 (w,s)=Create();a=s.FindHabitat("v").Residents[0];a.Water=0;a.Thirst=90;int emergencyTalk=0,longestEmergency=0;for(int i=0;i<600;i++){Advance(w,s,1d/60);emergencyTalk=a.Thirst>=80&&a.Action==SurvivalAction.Talking?emergencyTalk+1:0;longestEmergency=Math.Max(longestEmergency,emergencyTalk);}Check(longestEmergency<=2,"Desperate thirst allows only a bounded emergency request, not optional chatter");
 (w,s)=Create();a=s.FindHabitat("v").Residents[0];b=s.FindHabitat("v").Residents[1];a.Water=b.Water=0;a.Food=b.Food=0;sa=s.SocialState("v").Agents[0];sb=s.SocialState("v").Agents[1];k=sb.Knowledge[0];k.Evidence=EvidenceKind.Witnessed;k.Confidence=100;k.Quantity=20;k.Source=k.Origin=1;k.ObservedMinute=w.Minutes;k.Revision=1;sa.Relations[1].Trust=100;Advance(w,s,1d/60);int reported=sa.Relations[1].SharedResources[0];Check(sb.Relations[0].SharedResources[0]==1,"Speaker remembers the revision told to this listener");
 var memorySave=s.CaptureSave();Check(memorySave.Social[0].Agents[1].Relations[0].SharedResources[0]==1,"Conversation memory is included in save snapshots");memorySave.Social[0].Agents[1].Relations[0].SharedResources[0]=99;Check(sb.Relations[0].SharedResources[0]==1,"Saved conversation memory does not alias live state");
 Advance(w,s,20);Check(s.SocialState("v").Journal.Count(e=>e.Sequence>0&&e.Actor==1&&e.Listener==0&&e.Resource==0&&e.Kind==SocialEventKind.Shared&&e.ResourceQuantity==20)==1,"Repeated encounters do not rebroadcast the same unchanged resource report");
 (w,s)=Create();for(int minute=0;minute<72*60;minute++)Advance(w,s,1);Check(s.FindHabitat("v").Residents.All(x=>x.Alive&&x.Health>95),"Three-day run: supplied actors eat, drink and survive instead of remaining in a lethal activity loop");
 Check(s.SocialState("v").EventSequence<200,"Three-day stationary encounters do not flood the journal with repeated dialogue");
 (w,s)=Create(2);a=s.FindHabitat("v").Residents[0];b=s.FindHabitat("v").Residents[1];
 a.X=0;a.Z=0;b.X=0.75;b.Z=0;a.Water=b.Water=0;a.Food=b.Food=0;a.Thirst=b.Thirst=60;a.Hunger=b.Hunger=60;
 long startEvents=s.SocialState("v").EventSequence;
 for(int min=0;min<120;min++)Advance(w,s,1);
 double separation=Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Z-b.Z,2));
 long addedEvents=s.SocialState("v").EventSequence-startEvents;
 Check(separation>=5.0,"Adjacent starving residents separate and disperse instead of deadlocking");
 Check(addedEvents<25,"Adjacent starving residents do not endlessly repeat dialogue");
 Check(a.Alive&&b.Alive,"Adjacent starving residents disperse and survive");
 Console.WriteLine(count+" liveness tests passed.");
 }}
