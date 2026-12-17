using System;
using System.Linq;
using System.Text.Json;
using WorldFoundation;
class SocialTests
{
    static int passed;static void Check(bool ok,string message){if(!ok)throw new Exception(message);passed++;Console.WriteLine("PASS "+message);}
    static WorldSettings Config(){var w=new WorldSettings();for(int i=0;i<2;i++)w.Villages.Add(new VillageDefinition{Id="v"+i,MeanTemperature=22,DailyTemperatureSwing=0,Weather=new WeatherPercentages{Sunny=100,Cloudy=0,Rain=0,Storm=0,Fog=0}});return w;}
    static SurvivorTraits[] Traits()=>new[]{new SurvivorTraits{Id="p0",InitialFood=0,InitialWater=0,Sociability=100,Cooperation=100,Generosity=100,Secrecy=0,Gossip=100},new SurvivorTraits{Id="p1",InitialFood=0,InitialWater=0,Sociability=100,Cooperation=100,Generosity=100,Secrecy=0,Gossip=100},new SurvivorTraits{Id="p2",InitialFood=0,InitialWater=0,Sociability=100,Cooperation=100,Generosity=100,Secrecy=0,Gossip=100}};
    static HabitatDefinition[] Habitats(){var h=new HabitatDefinition[2];for(int i=0;i<2;i++)h[i]=new HabitatDefinition{VillageId="v"+i,Navigation=NavigationGrid.Open(64,64),Placements=new[]{new SurvivorPlacement{ProfileId="p0",HomeX=0,WaterX=0,FoodX=0},new SurvivorPlacement{ProfileId="p1",HomeX=2,WaterX=2,FoodX=2},new SurvivorPlacement{ProfileId="p2",HomeX=4,WaterX=4,FoodX=4}},Resources=new[]{new ResourceSiteDefinition{Id="water",Kind=ResourceKind.Water,X=24,Z=0,Initial=3,Capacity=3,RenewalPerDay=0,DetectionMetres=4},new ResourceSiteDefinition{Id="food",Kind=ResourceKind.Food,X=-24,Z=0,Initial=3,Capacity=3,RenewalPerDay=0,DetectionMetres=4}}};return h;}
    static SurvivalRules Rules()=>new SurvivalRules{Social=new SocialRules{Enabled=true,ContactCooldownMinutes=.2,PerceptionSeconds=1,PactMinutes=10,RendezvousWaitMinutes=2}};
    static string Json(object value)=>JsonSerializer.Serialize(value,new JsonSerializerOptions{IncludeFields=true});
    static void Advance(WorldClockClimate w,SurvivalSimulation s,double minutes){w.Advance(minutes);s.Update(true);}
    static void Main(){try{Run();}catch(Exception e){Console.Error.WriteLine(e);Environment.Exit(1);}}
    static void Run()
    {
        var world=new WorldClockClimate(Config());var sim=new SurvivalSimulation(world,Rules(),Traits(),Habitats());
        var probeWorld=new WorldClockClimate(Config());var probe= new SurvivalSimulation(probeWorld,Rules(),Traits(),Habitats());
        var destination=typeof(SurvivalSimulation).GetMethod("SetSocialDestination",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        destination.Invoke(probe,new object[]{0,0,SurvivalAction.Migrating,12d,12d,360d,-1});
        var goal=probe.SocialState("v0").Agents[0];double deadline=goal.GoalDeadline;
        goal.LastProgressMinute=361;
        destination.Invoke(probe,new object[]{0,0,SurvivalAction.Migrating,12d,12d,362d,-1});
        Check(goal.GoalDeadline==deadline&&goal.LastProgressMinute==361,"Repeated identical migration destination preserves journey progress and deadline");
        destination.Invoke(probe,new object[]{0,0,SurvivalAction.Migrating,14d,12d,363d,-1});
        Check(goal.DestinationX==14&&goal.GoalDeadline==378,"A changed destination starts a new journey");
        Check(sim.SocialState("v0").Agents.All(a=>a.Knowledge.All(k=>k.Evidence==EvidenceKind.Unknown)),"No resource knowledge at birth, despite authored legacy access positions");
        Advance(world,sim,1d/60);Check(sim.SocialState("v0").Agents.All(a=>a.Knowledge.All(k=>k.Evidence==EvidenceKind.Unknown)),"Distant stock and coordinates do not leak through perception or conversation");
        Check(sim.SocialState("v0").Agents.Any(a=>a.PactPartner>=0),"Nearby cooperative seekers agree to split search and meet again");
        var w2=new WorldClockClimate(Config());var s2=new SurvivalSimulation(w2,Rules(),Traits(),Habitats());var know=s2.SocialState("v0").Agents[1].Knowledge[0];know.Evidence=EvidenceKind.Witnessed;know.Confidence=100;know.Quantity=3;know.Source=know.Origin=1;
        foreach(var a in s2.SocialState("v0").Agents)foreach(var r in a.Relations)r.Trust=100;
        Advance(w2,s2,1d/60);var received=s2.SocialState("v0").Agents[0].Knowledge[0];
        Check(received.Evidence==EvidenceKind.Hearsay&&received.Source==1&&received.Origin==1&&received.Hops==1&&received.Confidence<100,"Face-to-face information preserves source, evidence and reduced confidence");
        Check(!ReferenceEquals(received,know),"Private memories are independent objects");
        var selfish=Traits();selfish[1].Generosity=0;selfish[1].Secrecy=100;selfish[1].Cooperation=100;world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,Rules(),selfish,Habitats());know=sim.SocialState("v0").Agents[1].Knowledge[0];know.Evidence=EvidenceKind.Witnessed;know.Confidence=100;know.Quantity=3;know.Source=know.Origin=1;
        foreach(var a in sim.SocialState("v0").Agents)foreach(var r in a.Relations)r.Trust=100;
        Advance(world,sim,1d/60);Check(sim.SocialState("v0").Journal.Any(e=>e.Sequence>0&&e.Kind==SocialEventKind.Withheld),"Secretive informant may withhold a location instead of transferring it");
        Check(sim.SocialState("v0").Agents[0].Knowledge[0].Evidence==EvidenceKind.Unknown&&sim.SocialState("v0").Agents[0].Relations[1].Suspicion>0,"Refusal creates suspicion but reveals no location");
        world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,Rules(),Traits(),Habitats());sim.FindHabitat("v0").Residents[0].Thirst=80;
        Advance(world,sim,1d/60);Check(sim.SocialState("v0").Journal.Any(e=>e.Sequence>0&&e.Kind==SocialEventKind.Inferred&&e.Resource==-1&&e.Confidence==20),"Healthy appearance produces only a weak inference without coordinates");
        world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,Rules(),Traits(),Habitats());var claim=sim.SocialState("v0").Agents[0].Relations[2];claim.Suspicion=80;claim.AccusationSource=claim.AccusationOrigin=0;claim.AccusationEvidence=EvidenceKind.Witnessed;sim.SocialState("v0").Agents[2].NextContact=world.Minutes+10;
        Advance(world,sim,1d/60);var rumour=sim.SocialState("v0").Agents[1].Relations[2];Check(rumour.AccusationEvidence==EvidenceKind.Hearsay&&rumour.AccusationOrigin==0&&rumour.AccusationHops==1&&rumour.Suspicion<80&&rumour.Trust<50,"Rumour relays preserve provenance, attenuate belief and affect trust");
        Check(sim.SocialState("v0").Agents[1].Knowledge.All(k=>k.Evidence==EvidenceKind.Unknown),"An accusation never creates resource knowledge");
        var occluded=Habitats();foreach(var habitat in occluded){var g=habitat.Navigation;for(int c=0;c<g.Count;c++)if(g.X(c)==12)g.Edges[c]=0;for(int c=0;c<g.Count;c++)for(int d=0;d<8;d++)if((g.Edges[c]&(1<<d))!=0&&!g.ValidCell(g.Neighbor(c,d)))g.Edges[c]&=(byte)~(1<<d);habitat.Resources[0].DetectionMetres=80;}
        var sight=Rules();sight.Social.SightMetres=80;world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,sight,Traits(),occluded);Advance(world,sim,1d/60);Check(sim.SocialState("v0").Agents.All(a=>a.Knowledge[0].Evidence==EvidenceKind.Unknown),"Static obstacle blocks perception even within detection radius");
        var close=Habitats();foreach(var h in close){h.Resources[0].X=1;h.Resources[0].Z=2;h.Resources[1].X=3;h.Resources[1].Z=-2;}
        world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,Rules(),Traits(),close);Advance(world,sim,2);var population=sim.FindHabitat("v0");Check(Math.Abs(sim.SocialState("v0").Stock[0]+population.Residents.Sum(a=>a.Water)-3)<1e-8,"Gathering conserves finite water between site and inventories");
        world=new WorldClockClimate(Config());sim=new SurvivalSimulation(world,Rules(),Traits(),Habitats());Advance(world,sim,90);
        Check(sim.SocialState("v0").Agents.Any(a=>a.Knowledge.Any(k=>k.Evidence==EvidenceKind.Witnessed)),"Exploration discovers a physical resource without preloaded knowledge");
        Check(sim.SocialState("v0").Stock.All(x=>x>=0&&x<=3),"Finite sites never provide negative or invented stock");
        var saveWorld=world.CaptureSave();var save=sim.CaptureSave();var untouched=Json(save);Advance(world,sim,60);var expected=Json(sim.CaptureSave());
        Check(Json(save)==untouched,"Snapshots deeply own knowledge, relations, journals and search memory");
        world.RestoreSave(saveWorld);sim.RestoreSave(save);Advance(world,sim,60);Check(Json(sim.CaptureSave())==expected,"Mid-search save/load exactly preserves dialogue, RNG, pacts and movement");
        var corrupt=sim.CaptureSave();corrupt.Social[0].Agents[0].Knowledge[0].Confidence=double.NaN;bool rejected=false;try{sim.ValidateSave(corrupt,world.Minutes);}catch(ArgumentException){rejected=true;}Check(rejected,"Corrupt beliefs rejected before restore");
        var wa=new WorldClockClimate(Config());var wb=new WorldClockClimate(Config());var sa=new SurvivalSimulation(wa,Rules(),Traits(),Habitats());var sb=new SurvivalSimulation(wb,Rules(),Traits(),Habitats());wa.SelectVillage(0);
        for(int i=0;i<120;i++){wa.Advance(1);sa.Update();}wb.Advance(120);sb.Update(true);Check(Json(sa.CaptureSave())==Json(sb.CaptureSave()),"Social and survival results are identical across LOD batching");
        var limitedWorld=new WorldClockClimate(Config());var limited=new SurvivalSimulation(limitedWorld,Rules(),Traits(),Habitats());limitedWorld.Advance(120);bool bounded=true;for(int i=0;i<800;i++){long before=limited.Habitats.Sum(h=>h.CompletedTicks);limited.Update(false,20);bounded&=limited.Habitats.Sum(h=>h.CompletedTicks)-before<=20;}Check(bounded&&Json(limited.CaptureSave())==Json(sb.CaptureSave()),"Frame work budget caps catch-up without dropping or changing social ticks");
        long bytes=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<1000;i++){wa.Advance(1d/60);sa.Update();}Check(GC.GetAllocatedBytesForCurrentThread()==bytes,"Warmed exploration, perception and social ticks allocate zero bytes");
        Console.WriteLine(passed+" social system tests passed.");
    }
}
