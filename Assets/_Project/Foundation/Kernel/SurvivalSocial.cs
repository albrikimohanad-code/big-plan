using System;
namespace WorldFoundation
{
    public sealed partial class SurvivalSimulation
    {
        SocialHabitatState[] social;
        public bool DiscoveryEnabled=>rules.Social.Enabled;
        public SocialHabitatState SocialState(string village){if(social!=null)for(int i=0;i<social.Length;i++)if(social[i].VillageId==village)return social[i];return null;}
        public ResourceSiteDefinition ResourceDefinition(string village,int index){for(int i=0;i<habitats.Length;i++)if(habitats[i].VillageId==village&&index>=0&&index<habitats[i].Resources.Length)return habitats[i].Resources[index].Copy();return null;}
        void InitializeSocial()
        {
            if(!DiscoveryEnabled)return;social=new SocialHabitatState[states.Length];
            for(int v=0;v<states.Length;v++)
            {
                var sites=habitats[v].Resources ?? Array.Empty<ResourceSiteDefinition>();
                habitats[v].Resources=sites;
                if(sites.Length>128)throw new ArgumentException("Author 0..128 resource sites per village and bake placements.");
                var ids=new System.Collections.Generic.HashSet<string>();double food=0,water=0;
                foreach(var r in sites)
                {
                    if(r==null||string.IsNullOrWhiteSpace(r.Id)||!ids.Add(r.Id)||!Enum.IsDefined(typeof(ResourceKind),r.Kind)||!SurvivorTraits.Range(r.Capacity,0,100000)||!SurvivorTraits.Range(r.Initial,0,r.Capacity)||!SurvivorTraits.Range(r.RenewalPerDay,0,100000)||!SurvivorTraits.Range(r.DetectionMetres,1,80))throw new ArgumentException("Invalid resource site in "+habitats[v].VillageId);
                    int rCell = habitats[v].Navigation.Cell(r.X, r.Z);
                    if (!habitats[v].Navigation.ValidCell(rCell))
                    {
                        r.X = habitats[v].Navigation.OriginX + (habitats[v].Navigation.Width * habitats[v].Navigation.CellSize * 0.5);
                        r.Z = habitats[v].Navigation.OriginZ + (habitats[v].Navigation.Height * habitats[v].Navigation.CellSize * 0.5);
                    }
                    if(r.Kind==ResourceKind.Water)water+=r.Capacity;else food+=r.Capacity;
                }
                if(food>habitats[v].FoodCapacity)habitats[v].FoodCapacity=food;
                if(water>habitats[v].WaterCapacity)habitats[v].WaterCapacity=water;
                int cohort=states[v].Residents.Length;
                var h=new SocialHabitatState{VillageId=states[v].VillageId,Stock=new double[sites.Length],Agents=new SocialAgentState[cohort],Journal=new SocialEvent[rules.Social.JournalCapacity],Factions=new FactionState[8],FactionCount=0,NextFactionId=1};social[v]=h;
                for(int r=0;r<sites.Length;r++)h.Stock[r]=sites[r].Initial;
                for(int p=0;p<cohort;p++)
                {
                    var a=new SocialAgentState{Knowledge=new ResourceKnowledge[sites.Length],Relations=new SocialRelation[cohort],RandomState=(uint)(p+1)*2654435761u,OwnedResource=-1,EmployerAgent=-1,Employees=new int[4]{-1,-1,-1,-1},EmployeeCount=0,PatrolLeg=0,FactionId=0,IsFactionLeader=false,FactionLoyalty=50.0};h.Agents[p]=a;
                    if(villageProfiles[v][p].IsNightGuard)
                    {
                        double mx=habitats[v].MarketX,mz=habitats[v].MarketZ;
                        if(mx==0&&mz==0){mx=habitats[v].Placements[p].HomeX;mz=habitats[v].Placements[p].HomeZ;}
                        a.PatrolFromX=mx-8;a.PatrolFromZ=mz-8;a.PatrolToX=mx+8;a.PatrolToZ=mz+8;
                    }
                    for(int r=0;r<sites.Length;r++)a.Knowledge[r]=new ResourceKnowledge();for(int q=0;q<cohort;q++){var rel=new SocialRelation{SharedResources=new int[sites.Length],SharedRumours=null};Array.Fill(rel.SharedResources,-1);a.Relations[q]=rel;}
                }
                EnsureInitialTerritories(v);
                SumStocks(v);
            }
        }

        public void EnsureInitialTerritories(int v)
        {
            var h = social[v];
            if (h == null || h.TerritoryCount > 0) return;
            int cohort = states[v].Residents.Length;
            var nav = habitats[v].Navigation;
            if (nav != null && (nav.CellOwnerResident == null || nav.CellOwnerResident.Length != nav.Count))
                nav.CellOwnerResident = new ushort[nav.Count];

            for (int p = 0; p < cohort && p < SocialHabitatState.MaxTerritoryNodes; p++)
            {
                var sp = states[v].Residents[p];
                var place = habitats[v].Placements[p];
                double hx = place.ShelterX != 0 ? place.ShelterX : place.HomeX;
                double hz = place.ShelterZ != 0 ? place.ShelterZ : place.HomeZ;
                int c1 = -1, c2 = -1;
                if (nav != null)
                {
                    int cell = nav.Cell(hx, hz);
                    if (!nav.ValidCell(cell))
                    {
                        for (int r = 1; r <= 8; r++)
                        {
                            for (int dx = -r; dx <= r; dx++)
                            {
                                for (int dz = -r; dz <= r; dz++)
                                {
                                    int c = nav.Cell(hx + dx * nav.CellSize, hz + dz * nav.CellSize);
                                    if (nav.ValidCell(c)) { cell = c; hx = nav.X(c); hz = nav.Z(c); goto Snapped; }
                                }
                            }
                        }
                    }
                Snapped:
                    c1 = cell;
                    if (nav.ValidCell(c1))
                    {
                        nav.CellOwnerResident[c1] = (ushort)(p + 1);
                        for (int d = 0; d < 8; d++)
                        {
                            int n = nav.Neighbor(c1, d);
                            if (nav.ValidCell(n) && nav.CellOwnerResident[n] == 0)
                            {
                                c2 = n;
                                nav.CellOwnerResident[c2] = (ushort)(p + 1);
                                break;
                            }
                        }
                    }
                }
                if (c2 < 0) c2 = c1;

                h.Territories[p] = new TerritoryNodeRecord
                {
                    Id = h.NextTerritoryId++,
                    OriginOwnerResident = p,
                    OriginOwnerProfile = sp.ProfileId,
                    ColorIndex = p % 12,
                    SuzerainFactionId = -1,
                    ParentTerritoryId = -1,
                    Sovereignty = SovereigntyKind.Sovereign,
                    Archetype = FactionKind.None,
                    CenterX = hx,
                    CenterZ = hz,
                    Radius = 1.0,
                    Cohesion = 100.0,
                    TributeRate = 0.0,
                    VisibilityMask = 0xFFFFFFFFu,
                    Active = true,
                    Cell1 = c1,
                    Cell2 = c2,
                    CellCount = 2
                };
                h.TerritoryCount++;
            }
        }

        public void ExpandResidentTerritoryCells(int v, int p, int targetCellCount)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return;
            var h = social[v];
            var nav = habitats[v].Navigation;
            if (nav == null || nav.CellOwnerResident == null) return;
            int ti = -1;
            for (int i = 0; i < h.TerritoryCount; i++)
            {
                if (h.Territories[i].Active && h.Territories[i].OriginOwnerResident == p)
                {
                    ti = i;
                    break;
                }
            }
            if (ti < 0) return;
            var t = h.Territories[ti];
            int rootCell = t.Cell1 >= 0 && nav.ValidCell(t.Cell1) ? t.Cell1 : nav.Cell(t.CenterX, t.CenterZ);
            if (!nav.ValidCell(rootCell)) return;

            ushort ownerId = (ushort)(p + 1);
            int allocated = t.CellCount;
            int maxRadius = targetCellCount >= 25 ? 4 : 2;
            for (int r = 1; r <= maxRadius && allocated < targetCellCount; r++)
            {
                for (int dx = -r; dx <= r && allocated < targetCellCount; dx++)
                {
                    for (int dz = -r; dz <= r && allocated < targetCellCount; dz++)
                    {
                        int c = nav.Cell(nav.X(rootCell) + dx * nav.CellSize, nav.Z(rootCell) + dz * nav.CellSize);
                        if (nav.ValidCell(c) && nav.CellOwnerResident[c] == 0)
                        {
                            nav.CellOwnerResident[c] = ownerId;
                            allocated++;
                        }
                    }
                }
            }
            t.CellCount = allocated;
            t.Radius = targetCellCount >= 25 ? 3.5 : (targetCellCount >= 9 ? 2.2 : 1.0);
            h.Territories[ti] = t;
        }

        public bool ConfederateTerritory(int v, int territoryId, int suzerainFactionId, int parentTerritoryId)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return false;
            var h = social[v];
            for (int i = 0; i < h.TerritoryCount; i++)
            {
                if (h.Territories[i].Id == territoryId && h.Territories[i].Active)
                {
                    h.Territories[i].Sovereignty = SovereigntyKind.Confederated;
                    h.Territories[i].SuzerainFactionId = suzerainFactionId;
                    h.Territories[i].ParentTerritoryId = parentTerritoryId;
                    return true;
                }
            }
            return false;
        }

        public bool SubjugateTerritory(int v, int territoryId, int gangFactionId, int parentTerritoryId, double tributeRate = 0.20)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return false;
            var h = social[v];
            for (int i = 0; i < h.TerritoryCount; i++)
            {
                if (h.Territories[i].Id == territoryId && h.Territories[i].Active)
                {
                    h.Territories[i].Sovereignty = SovereigntyKind.OccupiedVassal;
                    h.Territories[i].SuzerainFactionId = gangFactionId;
                    h.Territories[i].ParentTerritoryId = parentTerritoryId;
                    h.Territories[i].TributeRate = Math.Clamp(tributeRate, 0.05, 0.40);
                    return true;
                }
            }
            return false;
        }

        public double CollectVassalTribute(int v, double minute)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return 0.0;
            var h = social[v];
            double emergencyReserve = 15.0; // Minimal subsistence reserve floor
            double currentFood = states[v].Food;
            if (currentFood <= emergencyReserve) return 0.0; // Strictly 0 tribute during famine!
            double surplus = currentFood - emergencyReserve;
            double totalExtracted = 0.0;
            for (int ti = 0; ti < h.TerritoryCount; ti++)
            {
                if (!h.Territories[ti].Active || h.Territories[ti].Sovereignty != SovereigntyKind.OccupiedVassal) continue;
                double demand = Math.Min(surplus * h.Territories[ti].TributeRate, 5.0);
                if (demand > 0.0)
                {
                    states[v].Food -= demand;
                    surplus -= demand;
                    totalExtracted += demand;
                    int targetFactionId = h.Territories[ti].SuzerainFactionId;
                    for (int fIdx = 0; fIdx < h.Factions.Length; fIdx++)
                    {
                        if (h.Factions[fIdx].Id == targetFactionId)
                        {
                            h.Factions[fIdx].WarehouseFood += demand;
                            break;
                        }
                    }
                }
                if (surplus <= 0.0) break;
            }
            return totalExtracted;
        }

        public int CreateClandestineCell(int v, int initiatorResident, int parentTerritoryId, uint visibilityMask)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return -1;
            var h = social[v];
            if (h.TerritoryCount >= SocialHabitatState.MaxTerritoryNodes) return -1;
            int tid = h.NextTerritoryId++;
            var plc = habitats[v].Placements[initiatorResident];
            double hx = plc.ShelterX != 0 ? plc.ShelterX : plc.HomeX;
            double hz = plc.ShelterZ != 0 ? plc.ShelterZ : plc.HomeZ;
            var sp = states[v].Residents[initiatorResident];
            h.Territories[h.TerritoryCount++] = new TerritoryNodeRecord
            {
                Id = tid,
                OriginOwnerResident = initiatorResident,
                OriginOwnerProfile = sp.ProfileId ?? ("res_" + initiatorResident),
                ColorIndex = 9,
                SuzerainFactionId = -1,
                ParentTerritoryId = parentTerritoryId,
                Sovereignty = SovereigntyKind.Clandestine,
                Archetype = FactionKind.RebelParty,
                CenterX = hx,
                CenterZ = hz,
                Radius = 4.0,
                Cohesion = 100.0,
                TributeRate = 0.0,
                VisibilityMask = visibilityMask,
                Active = true
            };
            return tid;
        }

        public bool TryGetTerritoryForObserver(int v, int territoryId, uint observerFactionMask, out TerritoryNodeRecord apparentTerritory)
        {
            apparentTerritory = default;
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return false;
            var h = social[v];
            for (int i = 0; i < h.TerritoryCount; i++)
            {
                if (h.Territories[i].Id == territoryId && h.Territories[i].Active)
                {
                    var t = h.Territories[i];
                    if (t.Sovereignty == SovereigntyKind.Clandestine)
                    {
                        if ((t.VisibilityMask & observerFactionMask) != 0)
                        {
                            apparentTerritory = t;
                            return true;
                        }
                        if (t.ParentTerritoryId > 0)
                        {
                            for (int pIdx = 0; pIdx < h.TerritoryCount; pIdx++)
                            {
                                if (h.Territories[pIdx].Id == t.ParentTerritoryId && h.Territories[pIdx].Active)
                                {
                                    apparentTerritory = h.Territories[pIdx];
                                    return true;
                                }
                            }
                        }
                        apparentTerritory = t;
                        apparentTerritory.Sovereignty = SovereigntyKind.Sovereign;
                        return true;
                    }
                    apparentTerritory = t;
                    return true;
                }
            }
            return false;
        }

        public bool EvaluatePursuitKinematics(int v, int pursuerResident, int fleeingResident, double exitGateX, double exitGateZ, out bool canCatch)
        {
            canCatch = false;
            if (v < 0 || v >= states.Length) return false;
            if (pursuerResident < 0 || pursuerResident >= states[v].Residents.Length || fleeingResident < 0 || fleeingResident >= states[v].Residents.Length) return false;
            var sPursuer = states[v].Residents[pursuerResident];
            var sFleeing = states[v].Residents[fleeingResident];
            double dGate = Distance(sFleeing.X, sFleeing.Z, exitGateX, exitGateZ);
            double dPursuer = Distance(sPursuer.X, sPursuer.Z, sFleeing.X, sFleeing.Z);
            if (dPursuer > 25.0) { canCatch = false; return true; } // Beyond jurisdiction clamp
            double vFlee = 4.8;
            double tGate = dGate / vFlee;
            if (dPursuer > 0.5 && (dPursuer / 1.0 > tGate))
            {
                canCatch = false; // Issue bounty instead
                return true;
            }
            canCatch = true;
            return true;
        }

        public bool EvaluatePursuitKinematics(int v, int pursuerResident, int fleeingResident, out bool canCatch)
        {
            double gx = states[v].ExitX != 0 ? states[v].ExitX : (habitats[v].MarketX - 6.0);
            double gz = states[v].ExitZ != 0 ? states[v].ExitZ : (habitats[v].MarketZ - 6.0);
            return EvaluatePursuitKinematics(v, pursuerResident, fleeingResident, gx, gz, out canCatch);
        }

        public void CascadeLiberation(int v, int defeatedSuzerainFactionId)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return;
            var h = social[v];
            for (int ti = 0; ti < h.TerritoryCount; ti++)
            {
                if (!h.Territories[ti].Active) continue;
                if (h.Territories[ti].SuzerainFactionId == defeatedSuzerainFactionId)
                {
                    h.Territories[ti].SuzerainFactionId = -1;
                    h.Territories[ti].ParentTerritoryId = -1;
                    h.Territories[ti].Sovereignty = SovereigntyKind.Sovereign;
                    h.Territories[ti].TributeRate = 0.0;
                }
            }
        }

        public void EnsureInitialTerritories(string village)
        {
            int v = FindVillageIndex(village);
            if (v >= 0) EnsureInitialTerritories(v);
        }
        public bool ConfederateTerritory(string village, int territoryId, int suzerainFactionId, int parentTerritoryId)
        {
            int v = FindVillageIndex(village);
            return v >= 0 && ConfederateTerritory(v, territoryId, suzerainFactionId, parentTerritoryId);
        }
        public bool SubjugateTerritory(string village, int territoryId, int gangFactionId, int parentTerritoryId, double tributeRate = 0.20)
        {
            int v = FindVillageIndex(village);
            return v >= 0 && SubjugateTerritory(v, territoryId, gangFactionId, parentTerritoryId, tributeRate);
        }
        public double CollectVassalTribute(string village, double minute)
        {
            int v = FindVillageIndex(village);
            return v >= 0 ? CollectVassalTribute(v, minute) : 0.0;
        }
        public int CreateClandestineCell(string village, int initiatorResident, int parentTerritoryId, uint visibilityMask)
        {
            int v = FindVillageIndex(village);
            return v >= 0 ? CreateClandestineCell(v, initiatorResident, parentTerritoryId, visibilityMask) : -1;
        }
        public bool EvaluatePursuitKinematics(string village, int pursuerResident, int fleeingResident, out bool canCatch)
        {
            canCatch = false;
            int v = FindVillageIndex(village);
            return v >= 0 && EvaluatePursuitKinematics(v, pursuerResident, fleeingResident, out canCatch);
        }
        public void CascadeLiberation(string village, int defeatedSuzerainFactionId)
        {
            int v = FindVillageIndex(village);
            if (v >= 0) CascadeLiberation(v, defeatedSuzerainFactionId);
        }
        int FindVillageIndex(string village)
        {
            if (social == null) return -1;
            for (int i = 0; i < social.Length; i++)
                if (social[i] != null && social[i].VillageId == village) return i;
            return -1;
        }
        static double Distance(double x,double z,double xx,double zz){double dx=x-xx,dz=z-zz;return Math.Sqrt(dx*dx+dz*dz);}
        static double Roll(SocialAgentState a){uint x=a.RandomState;x^=x<<13;x^=x>>17;x^=x<<5;a.RandomState=x;return x/(double)uint.MaxValue;}
        static double ReputationConcern(SurvivorTraits p)=>p.Sociability*.45+p.Cooperation*.35+(100-p.Secrecy)*.20;
        // Conservative static visibility uses the same obstacle graph in loaded and unloaded villages.
        bool Visible(int v,double x,double z,double xx,double zz,double radius)
        {
            if(Distance(x,z,xx,zz)>radius)return false;var g=habitats[v].Navigation;int from=g.Cell(x,z),to=g.Cell(xx,zz);if(!g.ValidCell(from)||!g.ValidCell(to))return false;
            int count=Math.Max(1,(int)Math.Ceiling(Distance(x,z,xx,zz)/(g.CellSize*.4)));int last=from;
            for(int n=1;n<=count;n++){int c=g.Cell(x+(xx-x)*n/count,z+(zz-z)*n/count);if(!g.ValidCell(c))return false;if(c!=last){bool edge=false;for(int d=0;d<8;d++)if((g.Edges[last]&(1<<d))!=0&&g.Neighbor(last,d)==c){edge=true;break;}if(!edge)return false;}last=c;}return true;
        }
        void Log(int v,int p,int q,SocialEventKind kind,SocialReason reason,double time,int resource=-1,int subject=-1,EvidenceKind evidence=EvidenceKind.Unknown,double confidence=0,int origin=-1,int hops=0)
        {
            var h=social[v];var s=states[v].Residents[p];bool observed=kind==SocialEventKind.Discovered||kind==SocialEventKind.Depleted;double quantity=resource<0?0:observed?h.Stock[resource]:h.Agents[p].Knowledge[resource].Quantity;double observedAt=resource<0?time:observed?time:h.Agents[p].Knowledge[resource].ObservedMinute;h.Journal[h.JournalCursor]=new SocialEvent{Sequence=++h.EventSequence,Minute=time,Actor=p,Listener=q,Subject=subject,Resource=resource,Kind=kind,Reason=reason,Evidence=evidence,Confidence=confidence,Origin=origin,Hops=hops,X=s.X,Z=s.Z,ObservationMinute=observedAt,ResourceQuantity=quantity};h.JournalCursor=(h.JournalCursor+1)%h.Journal.Length;h.JournalCount=Math.Min(h.Journal.Length,h.JournalCount+1);
        }
        void SumStocks(int v){double f=0,w=0;for(int r=0;r<social[v].Stock.Length;r++)if(habitats[v].Resources[r].Kind==ResourceKind.Water)w+=social[v].Stock[r];else f+=social[v].Stock[r];states[v].Food=f;states[v].Water=w;}
        void SocialTick(int v,double minute,WeatherKind weather,bool freshWater)
        {
            var h=social[v];var sites=habitats[v].Resources;
            var geo=world.Villages[villageIndices[v]].Definition.Geography;
            int cohort=states[v].Residents.Length;
            for(int r=0;r<sites.Length;r++)
            {
                var site=sites[r];
                double difficulty=geo.ResourceDifficulty(site.Kind);
                double growth=site.Kind==ResourceKind.Food&&(weather==WeatherKind.Snow||weather==WeatherKind.Heatwave)?.25:1;
                
                int workerCount=0;
                for(int p=0;p<cohort;p++)
                {
                    var s=states[v].Residents[p];var a=h.Agents[p];
                    if(s.Alive&&s.Action==SurvivalAction.Working&&a.TargetResource==r&&Distance(s.X,s.Z,site.X,site.Z)<=2.5)
                        workerCount++;
                }

                if(site.RenewalPerDay>0)
                {
                    double passiveRenewal=(site.RenewalPerDay/difficulty)*growth*(rules.StepMinutes/1440.0);
                    h.Stock[r]=Math.Min(site.Capacity,h.Stock[r]+passiveRenewal);
                }

                if(workerCount>0&&site.RenewalPerDay>0)
                {
                    double teamSynergy=1.0+0.25*(workerCount-1);
                    double activeLaborPerHour=site.Kind==ResourceKind.Water?2.4:2.0;
                    double laborYield=workerCount*activeLaborPerHour*(teamSynergy/difficulty)*growth*(rules.StepMinutes/60.0);

                    if(site.Kind==ResourceKind.Water)
                    {
                        for(int p=0;p<cohort;p++)
                        {
                            var sp=states[v].Residents[p];var ap=h.Agents[p];
                            if(!sp.Alive||sp.Action!=SurvivalAction.Working||ap.TargetResource!=r||Distance(sp.X,sp.Z,site.X,site.Z)>2.5)continue;
                            if(sp.Thirst>30.0&&laborYield>0.0001)
                            {
                                double drink=Math.Min(laborYield,Math.Min(0.5,sp.Thirst/50.0));
                                sp.Thirst=Math.Max(0,sp.Thirst-drink*50.0);
                                laborYield-=drink;
                            }
                        }
                    }
                    else if(site.Kind==ResourceKind.Food)
                    {
                        for(int p=0;p<cohort;p++)
                        {
                            var sp=states[v].Residents[p];var ap=h.Agents[p];
                            if(!sp.Alive||sp.Action!=SurvivalAction.Working||ap.TargetResource!=r||Distance(sp.X,sp.Z,site.X,site.Z)>2.5)continue;
                            if(sp.Hunger>30.0&&laborYield>0.0001)
                            {
                                double eat=Math.Min(laborYield,Math.Min(0.5,sp.Hunger/30.0));
                                sp.Hunger=Math.Max(0,sp.Hunger-eat*30.0);
                                laborYield-=eat;
                            }
                        }
                    }
                    h.Stock[r]=Math.Min(site.Capacity,h.Stock[r]+laborYield);

                    if(workerCount>1)
                    {
                        for(int p=0;p<cohort;p++)
                        {
                            var sp=states[v].Residents[p];var ap=h.Agents[p];
                            if(!sp.Alive||sp.Action!=SurvivalAction.Working||ap.TargetResource!=r||Distance(sp.X,sp.Z,site.X,site.Z)>2.5)continue;
                            sp.Fatigue=Math.Max(0,sp.Fatigue-4.0*(rules.StepMinutes/60.0));
                            for(int q=p+1;q<cohort;q++)
                            {
                                var sq=states[v].Residents[q];var aq=h.Agents[q];
                                if(!sq.Alive||sq.Action!=SurvivalAction.Working||aq.TargetResource!=r||Distance(sq.X,sq.Z,site.X,site.Z)>2.5)continue;
                                if(minute>=ap.Relations[q].NextContactMinute)
                                {
                                    ap.Relations[q].NextContactMinute=minute+15.0;
                                    aq.Relations[p].NextContactMinute=minute+15.0;
                                    bool exploited=(ap.ContractKind==LaborContractKind.ExploitedLabor&&ap.ContractEmployer==q)||(aq.ContractKind==LaborContractKind.ExploitedLabor&&aq.ContractEmployer==p);
                                    if(!exploited)
                                    {
                                        ap.Relations[q].Trust=Clamp(ap.Relations[q].Trust+3,0,100);
                                        aq.Relations[p].Trust=Clamp(aq.Relations[p].Trust+3,0,100);
                                        ap.Relations[q].Resentment=Math.Max(0,ap.Relations[q].Resentment-5);
                                        aq.Relations[p].Resentment=Math.Max(0,aq.Relations[p].Resentment-5);
                                        Log(v,p,q,SocialEventKind.WorkedTogether,SocialReason.Labor,minute,r,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            SumStocks(v);
            double hoursStep = rules.StepMinutes / 60.0;
            TickAgriculture(v, minute, hoursStep, weather);
            TickProcessingFacilities(v, minute, hoursStep);
            TickFaunaEcosystem(v, minute, hoursStep);
            DayPhase currentPhase=ResolveDayPhase(minute);
            if(currentPhase==DayPhase.Market&&(habitats[v].MarketX!=0||habitats[v].MarketZ!=0))
            {
                if(states[v].HasPublicWarehouse)
                {
                    for(int p=0;p<cohort;p++)
                    {
                        var sp=states[v].Residents[p];var tp=villageProfiles[v][p];
                        if(!sp.Alive||tp.Generosity<70||tp.Cooperation<60)continue;
                        if(Distance(sp.X,sp.Z,habitats[v].MarketX,habitats[v].MarketZ)>4.0)continue;
                        if(sp.Food>2.5&&states[v].WarehouseFoodStored<habitats[v].WarehouseFoodCapacity)
                        {
                            double dep=Math.Min(sp.Food-2.0,habitats[v].WarehouseFoodCapacity-states[v].WarehouseFoodStored);
                            dep=Math.Min(dep,0.5);sp.Food-=dep;states[v].WarehouseFoodStored+=dep;
                        }
                        if(sp.Water>2.0&&states[v].WarehouseWaterStored<habitats[v].WarehouseWaterCapacity)
                        {
                            double dep=Math.Min(sp.Water-1.5,habitats[v].WarehouseWaterCapacity-states[v].WarehouseWaterStored);
                            dep=Math.Min(dep,0.5);sp.Water-=dep;states[v].WarehouseWaterStored+=dep;
                        }
                    }
                }
            }
            if(states[v].HasPublicWarehouse)
            {
                int keeper=states[v].WarehouseKeeper;
                if(keeper>=0&&keeper<cohort)
                {
                    var keeperTraits=villageProfiles[v][keeper];
                    int starvingCount=0;
                    for(int p=0;p<cohort;p++)
                    {
                        var sp=states[v].Residents[p];
                        if(sp.Alive&&(sp.Hunger>60.0||sp.Thirst>60.0))starvingCount++;
                    }
                    bool villageFamine=(states[v].Food<5.0&&starvingCount>=2);
                    if(villageFamine&&states[v].WarehouseFoodStored>15.0&&(keeperTraits.Secrecy>50||keeperTraits.Generosity<35))
                    {
                        states[v].WarehouseLocked=true;
                        states[v].HoardingScore=states[v].WarehouseFoodStored*((double)starvingCount/cohort)*((100.0-keeperTraits.Generosity)/100.0);
                        for(int p=0;p<cohort;p++)
                        {
                            var sp=states[v].Residents[p];
                            if(sp.Alive&&(sp.Hunger>60.0||sp.Thirst>60.0))
                                h.Agents[p].WarehouseResentment=Math.Min(1000.0,h.Agents[p].WarehouseResentment+20.0*(rules.StepMinutes/60.0));
                        }
                    }
                    else
                    {
                        states[v].WarehouseLocked=false;
                        states[v].HoardingScore=Math.Max(0.0,states[v].HoardingScore-0.5*(rules.StepMinutes/60.0));
                    }
                }
                else
                {
                    states[v].WarehouseLocked=false;
                    states[v].HoardingScore=0.0;
                }
                double totalWarehouseResentment=0.0;
                for(int p=0;p<cohort;p++)if(states[v].Residents[p].Alive)totalWarehouseResentment+=h.Agents[p].WarehouseResentment;
                states[v].WarehouseResentment=totalWarehouseResentment;

                if(states[v].RevoltActive&&minute>=states[v].RevoltCooldown-1425.0)
                {
                    states[v].RevoltActive=false;
                }
                if(totalWarehouseResentment>=140.0&&!states[v].RevoltActive&&minute>=states[v].RevoltCooldown)
                {
                    states[v].RevoltActive=true;
                    states[v].RevoltCooldown=minute+1440.0;
                    int ousted=states[v].WarehouseKeeper;
                    states[v].WarehouseKeeper=-1;
                    states[v].WarehouseLocked=false;
                    states[v].HoardingScore=0.0;
                    states[v].WarehouseResentment=0.0;
                    for(int p=0;p<cohort;p++)
                    {
                        var sp=states[v].Residents[p];if(!sp.Alive)continue;
                        var ap=h.Agents[p];ap.WarehouseResentment=0.0;
                        if(ousted>=0&&ousted<cohort&&p!=ousted)
                        {
                            ap.Relations[ousted].Resentment=100.0;
                            ap.Relations[ousted].Trust=0.0;
                            ap.Relations[ousted].Suspicion=100.0;
                        }
                        if(sp.Hunger>40.0&&states[v].WarehouseFoodStored>0.1)
                        {
                            double dispense=Math.Min(1.5,Math.Min(states[v].WarehouseFoodStored,villageProfiles[v][p].FoodCarryCapacity-sp.Food));
                            states[v].WarehouseFoodStored-=dispense;
                            double eaten=Math.Min(dispense,Math.Min(1.0,sp.Hunger/30.0));
                            sp.Hunger=Math.Max(0.0,sp.Hunger-eaten*30.0);
                            sp.Food+=dispense-eaten;
                        }
                        if(sp.Thirst>40.0&&states[v].WarehouseWaterStored>0.1)
                        {
                            double dispense=Math.Min(1.5,Math.Min(states[v].WarehouseWaterStored,villageProfiles[v][p].WaterCarryCapacity-sp.Water));
                            states[v].WarehouseWaterStored-=dispense;
                            double drank=Math.Min(dispense,Math.Min(1.0,sp.Thirst/40.0));
                            sp.Thirst=Math.Max(0.0,sp.Thirst-drank*40.0);
                            sp.Water+=dispense-drank;
                        }
                        sp.Action=SurvivalAction.Revolting;
                    }
                    Log(v,ousted>=0?ousted:0,-1,SocialEventKind.WarehouseRevolt,SocialReason.Rebellion,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:ousted>=0?ousted:0);
                }
            }
            double resentmentDecay=0.5*rules.StepMinutes/1440.0;
            bool dayRolled=(long)Math.Floor(minute/1440.0)!=(long)Math.Floor((minute-rules.StepMinutes)/1440.0);
            for(int p=0;p<cohort;p++)
            {
                var s=states[v].Residents[p];var a=h.Agents[p];
                if(s.Departed)continue;
                if(a.Migrating)
                {
                    if(!s.Alive)
                    {
                        a.Migrating=false;
                        a.RoadTransitProgress=0.0;
                        continue;
                    }
                    int targetV=a.MigrationTargetVillage;
                    if(targetV>=0&&targetV<states.Length&&targetV!=v)
                    {
                        var geoSource=world.Villages[villageIndices[v]].Definition.Geography;
                        var geoTarget=world.Villages[villageIndices[targetV]].Definition.Geography;
                        double dxKm=geoTarget.MapXKm-geoSource.MapXKm;
                        double dzKm=geoTarget.MapYKm-geoSource.MapYKm;
                        double distKm=Math.Sqrt(dxKm*dxKm+dzKm*dzKm);
                        if(distKm<0.1)distKm=2.0;
                        double travelDurationMinutes=Math.Max(15.0,distKm/0.057);
                        a.RoadTransitProgress+=rules.StepMinutes/travelDurationMinutes;
                        if(a.RoadTransitProgress>=1.0)
                        {
                            TransferMigrant(v,targetV,p,minute);
                            continue;
                        }
                    }
                }
                if(s.Alive)
                {
                    var tp=villageProfiles[v][p];
                    double air=s.LastAirTemperature;
                    double lowerComfort=18.0-tp.ColdTolerance*0.09;
                    double upperComfort=28.0+tp.HeatTolerance*0.09;
                    double thermalStress=Math.Max(0.0,lowerComfort-air)*(1.0+s.Wetness*0.01)+Math.Max(0.0,air-upperComfort);
                    double dt=rules.StepMinutes;
                    if(s.Hunger<40.0&&s.Thirst<40.0&&thermalStress<=0.5)
                        a.Desperation=Math.Max(0.0,a.Desperation-0.25*(dt/60.0));
                    else
                    {
                        double deltaDesp=(thermalStress*0.08+(s.StarvingHours+s.DehydratedHours)*0.40-s.Morale*0.05)*(dt/60.0);
                        a.Desperation=Clamp(a.Desperation+deltaDesp,0.0,100.0);
                    }
                }
                if(a.ClaimedResource>=0&&Distance(s.X,s.Z,sites[a.ClaimedResource].X,sites[a.ClaimedResource].Z)>4.0)a.ClaimedResource=-1;
                for(int q=0;q<cohort;q++)if(q!=p&&a.Relations[q].Resentment>0)a.Relations[q].Resentment=Math.Max(0,a.Relations[q].Resentment-resentmentDecay);
                if(dayRolled)for(int sector=0;sector<64;sector++)if(a.Visits[sector]>0)a.Visits[sector]=(int)(a.Visits[sector]*0.98);
                if(!s.Alive||minute<a.NextPerception)continue;a.NextPerception=minute+rules.Social.PerceptionSeconds/60;
                double radius=rules.Social.SightMetres*(weather==WeatherKind.Fog?.45:weather==WeatherKind.Storm?.65:1);
                for(int r=0;r<sites.Length;r++)if(Visible(v,s.X,s.Z,sites[r].X,sites[r].Z,Math.Min(radius,sites[r].DetectionMetres)))ObserveResource(v,p,r,minute);
                for(int q=0;q<cohort;q++)if(q!=p)
                {
                    var other=states[v].Residents[q];
                    if(!other.Alive)
                    {
                        if(other.Buried||!Visible(v,s.X,s.Z,other.X,other.Z,radius))continue;
                        var rel=a.Relations[q];rel.LastSeenMinute=minute;rel.LastX=other.X;rel.LastZ=other.Z;
                        if(!rel.CorpseSeen)
                        {
                            rel.CorpseSeen=true;
                            Log(v,p,-1,SocialEventKind.CorpseSighted,SocialReason.Appearance,minute,subject:q,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                            if(villageProfiles[v][p].Prudence>55||(s.Hunger<=60&&s.Thirst<=60))
                            {
                                s.Morale=Math.Max(0,s.Morale-5);
                                a.DispersalUntil=Math.Max(a.DispersalUntil,minute+3.0);
                                a.DispersalFromX=other.X;a.DispersalFromZ=other.Z;
                            }
                        }
                        continue;
                    }
                    if(!Visible(v,s.X,s.Z,other.X,other.Z,radius))continue;
                    var relation=a.Relations[q];relation.Seen=true;relation.LastSeenMinute=minute;relation.LastX=other.X;relation.LastZ=other.Z;
                    if(a.ClaimedResource>=0)
                    {
                        var claimedSite=sites[a.ClaimedResource];
                        if(Distance(s.X,s.Z,claimedSite.X,claimedSite.Z)<=4.0&&Distance(s.X,s.Z,other.X,other.Z)<=6.0&&minute>=relation.NextContactMinute)
                        {
                            var oAgent=h.Agents[q];
                            if(oAgent.ContractKind!=LaborContractKind.None&&oAgent.ContractEmployer==p&&minute<oAgent.ContractExpires)
                            {
                                // Active contract, no confrontation
                            }
                            else
                            {
                                relation.NextContactMinute=minute+10.0;
                                double powerP = s.Health * 0.4 + villageProfiles[v][p].Endurance * 0.3 + (s.Food + s.Water) * 4.0 + (a.OwnedResource >= 0 ? 25.0 : 0.0) + a.EmployeeCount * 10.0;
                                double powerQ = other.Health * 0.4 + villageProfiles[v][q].Endurance * 0.3 + (other.Food + other.Water) * 4.0 + (oAgent.OwnedResource >= 0 ? 25.0 : 0.0) + oAgent.EmployeeCount * 10.0;
                                double vulnQ = (100.0 - other.Health) * 0.35 + Math.Max(other.Hunger, other.Thirst) * 0.50 + (100.0 - villageProfiles[v][q].Endurance) * 0.15;
                                bool coerced = (powerP - powerQ > 35.0) && (vulnQ > 50.0);
                                bool qDesperate=other.Hunger>60||other.Thirst>60||coerced;
                                double workerSkepticism = (100.0 - villageProfiles[v][q].Cooperation) * 0.5 + villageProfiles[v][q].Frugality * 0.3 + villageProfiles[v][q].Secrecy * 0.2;
                                double resWage = 1.0 + (other.Coins / 50.0) * 2.0;
                                double wageOffer = 2.5;
                                double persuasion = (wageOffer - resWage) / 1.5 + oAgent.Desperation / 20.0 + (villageProfiles[v][p].Sociability - workerSkepticism) / 25.0;
                                bool wageAccepted = s.Coins >= 2.0 && persuasion >= -0.5;

                                if(wageAccepted)
                                {
                                    a.OwnedResource=a.ClaimedResource;oAgent.EmployerAgent=p;
                                    bool alreadyEmp=false;for(int ei=0;ei<a.EmployeeCount;ei++)if(a.Employees[ei]==q){alreadyEmp=true;break;}
                                    if(!alreadyEmp&&a.EmployeeCount<4)a.Employees[a.EmployeeCount++]=q;

                                    oAgent.ContractKind=LaborContractKind.WageLabor;
                                    oAgent.ContractEmployer=p;
                                    oAgent.ContractExpires=minute+480.0;
                                    oAgent.TargetResource=a.ClaimedResource;other.Action=SurvivalAction.Working;oAgent.BusyUntil=minute+15.0;
                                    relation.Trust=Clamp(relation.Trust+8,0,100);
                                    h.Agents[q].Relations[p].Trust=Clamp(h.Agents[q].Relations[p].Trust+8,0,100);
                                    relation.Resentment=Math.Max(0,relation.Resentment-6);
                                    h.Agents[q].Relations[p].Suspicion=Math.Max(0,h.Agents[q].Relations[p].Suspicion-6);
                                    Log(v,p,q,SocialEventKind.LaborBargain,SocialReason.Labor,minute,a.ClaimedResource,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                }
                                else if(qDesperate)
                                {
                                    a.OwnedResource=a.ClaimedResource;oAgent.EmployerAgent=p;
                                    bool alreadyEmp=false;for(int ei=0;ei<a.EmployeeCount;ei++)if(a.Employees[ei]==q){alreadyEmp=true;break;}
                                    if(!alreadyEmp&&a.EmployeeCount<4)a.Employees[a.EmployeeCount++]=q;
                                    if(villageProfiles[v][p].Generosity>=60&&villageProfiles[v][p].Cooperation>=50&&!coerced)
                                    {
                                        oAgent.ContractKind=a.ContractKind=LaborContractKind.CharitableRelief;
                                        oAgent.ContractEmployer=a.ContractEmployer=p;
                                        oAgent.ContractExpires=a.ContractExpires=minute+120.0;
                                        if(other.Thirst>60&&s.Water>=0.3)
                                        {
                                             double relief=Math.Min(1.5,Math.Min(s.Water-0.2,villageProfiles[v][q].WaterCarryCapacity-other.Water));
                                            if(relief>0){other.Water+=relief;s.Water-=relief;}
                                        }
                                        if(other.Hunger>60&&s.Food>=0.3)
                                        {
                                            double relief=Math.Min(1.5,Math.Min(s.Food-0.2,villageProfiles[v][q].FoodCarryCapacity-other.Food));
                                            if(relief>0){other.Food+=relief;s.Food-=relief;}
                                        }
                                        oAgent.TargetResource=a.ClaimedResource;other.Action=SurvivalAction.Working;oAgent.BusyUntil=minute+15.0;
                                        relation.Trust=Clamp(relation.Trust+15,0,100);
                                        h.Agents[q].Relations[p].Trust=Clamp(h.Agents[q].Relations[p].Trust+20,0,100);
                                        relation.Resentment=Math.Max(0,relation.Resentment-10);
                                        h.Agents[q].Relations[p].Suspicion=Math.Max(0,h.Agents[q].Relations[p].Suspicion-15);
                                        Log(v,p,q,SocialEventKind.CharityFormed,SocialReason.Relief,minute,a.ClaimedResource,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                    }
                                    else if(villageProfiles[v][p].Cooperation>=50&&villageProfiles[v][p].Sociability>=40&&!coerced)
                                    {
                                        oAgent.ContractKind=a.ContractKind=LaborContractKind.FairCooperation;
                                        oAgent.ContractEmployer=a.ContractEmployer=p;
                                        oAgent.ContractExpires=a.ContractExpires=minute+120.0;
                                        oAgent.TargetResource=a.ClaimedResource;other.Action=SurvivalAction.Working;oAgent.BusyUntil=minute+15.0;
                                        relation.Trust=Clamp(relation.Trust+10,0,100);
                                        h.Agents[q].Relations[p].Trust=Clamp(h.Agents[q].Relations[p].Trust+10,0,100);
                                        relation.Resentment=Math.Max(0,relation.Resentment-8);
                                        h.Agents[q].Relations[p].Suspicion=Math.Max(0,h.Agents[q].Relations[p].Suspicion-8);
                                        Log(v,p,q,SocialEventKind.LaborBargain,SocialReason.Labor,minute,a.ClaimedResource,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                    }
                                    else
                                    {
                                        oAgent.ContractKind=LaborContractKind.ExploitedLabor;
                                        oAgent.ContractEmployer=p;
                                        oAgent.ContractExpires=minute+120.0;
                                        oAgent.TargetResource=a.ClaimedResource;other.Action=SurvivalAction.Working;oAgent.BusyUntil=minute+15.0;
                                        relation.Resentment=Math.Max(0,relation.Resentment-5);
                                        relation.Trust=Clamp(relation.Trust+4,0,100);
                                        h.Agents[q].Relations[p].Resentment=Clamp(h.Agents[q].Relations[p].Resentment+8,0,100);
                                        h.Agents[q].Relations[p].Suspicion=Clamp(h.Agents[q].Relations[p].Suspicion+10,0,100);
                                        Log(v,p,q,SocialEventKind.LaborBargain,SocialReason.Exploitation,minute,a.ClaimedResource,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                    }
                                }
                                else if(villageProfiles[v][p].Sociability<35&&villageProfiles[v][p].Secrecy>50)
                                {
                                    relation.Resentment=Clamp(relation.Resentment+12,0,100);
                                    var otherRel=h.Agents[q].Relations[p];
                                    otherRel.Suspicion=Clamp(otherRel.Suspicion+15,0,100);
                                    otherRel.Trust=Clamp(otherRel.Trust-10,0,100);
                                    Log(v,p,q,SocialEventKind.Threatened,SocialReason.Territory,minute,a.ClaimedResource,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                                    if(villageProfiles[v][q].Prudence>=35||(other.Hunger<=80&&other.Thirst<=80))
                                    {
                                        oAgent.DispersalFromX=s.X;oAgent.DispersalFromZ=s.Z;
                                        oAgent.DispersalUntil=minute+5.0;
                                        if(oAgent.TargetResource==a.ClaimedResource)
                                        {
                                            oAgent.Knowledge[a.ClaimedResource].RetryMinute=minute+15.0;
                                            CancelGoal(v,q);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    // Good appearance is weak circumstantial evidence, never a resource coordinate.
                    if((s.Thirst>65||s.Hunger>65)&&other.Fatigue<35&&other.Health>villageProfiles[v][q].MaxHealth*.8&&relation.Suspicion<20)
                    {relation.Suspicion=20;relation.AccusationRevision++;relation.AccusationEvidence=EvidenceKind.Inference;relation.AccusationSource=relation.AccusationOrigin=p;relation.AccusationHops=0;relation.AccusationMinute=minute;Log(v,p,q,SocialEventKind.Inferred,SocialReason.Appearance,minute,subject:q,evidence:EvidenceKind.Inference,confidence:20,origin:p);}
                }
            }
            SumStocks(v);
            UpdateFactions(v, minute);
        }
        int FindFreeFactionSlot(int v)
        {
            var facs = social[v].Factions;
            if (facs == null) return -1;
            for (int i = 0; i < facs.Length; i++)
                if (facs[i].Id <= 0) return i;
            return -1;
        }
        void DissolveFaction(int v, int fi, ref FactionState f, int cohort)
        {
            var h = social[v];
            if (f.WarehouseFood > 0)
            {
                double room = Math.Max(0.0, habitats[v].WarehouseFoodCapacity - states[v].WarehouseFoodStored);
                double toWh = Math.Min(room, f.WarehouseFood);
                states[v].WarehouseFoodStored += toWh;
                f.WarehouseFood -= toWh;
            }
            if (f.WarehouseWater > 0)
            {
                double room = Math.Max(0.0, habitats[v].WarehouseWaterCapacity - states[v].WarehouseWaterStored);
                double toWh = Math.Min(room, f.WarehouseWater);
                states[v].WarehouseWaterStored += toWh;
                f.WarehouseWater -= toWh;
            }
            if (f.WarehouseCoins > 0)
            {
                int livingCount = 0;
                for (int p = 0; p < cohort; p++)
                {
                    if (states[v].Residents[p].Alive && !states[v].Residents[p].Departed)
                        livingCount++;
                }
                if (livingCount > 0)
                {
                    double share = Math.Round(f.WarehouseCoins / livingCount, 2, MidpointRounding.AwayFromZero);
                    double distributed = 0;
                    for (int p = 0; p < cohort; p++)
                    {
                        if (states[v].Residents[p].Alive && !states[v].Residents[p].Departed)
                        {
                            states[v].Residents[p].Coins += share;
                            distributed += share;
                        }
                    }
                    double remainder = Math.Round(f.WarehouseCoins - distributed, 2, MidpointRounding.AwayFromZero);
                    states[v].VillageTreasury += remainder;
                }
                else
                {
                    states[v].VillageTreasury += f.WarehouseCoins;
                }
                f.WarehouseCoins = 0;
            }
            CascadeLiberation(v, f.Id);
            h.Factions[fi] = default;
            h.FactionCount = Math.Max(0, h.FactionCount - 1);
        }
        void UpdateFactions(int v, double minute)
        {
            var h = social[v];
            if (h.Factions == null) return;
            var sites = habitats[v].Resources;
            int cohort = states[v].Residents.Length;

            // 1. Maintain and prune existing factions
            for (int fi = 0; fi < h.Factions.Length; fi++)
            {
                if (h.Factions[fi].Id <= 0) continue;
                var f = h.Factions[fi];

                int activeCount = 0;
                double sumCurrentX = 0, sumCurrentZ = 0;
                double sumHomeX = 0, sumHomeZ = 0;
                double totalHealth = 0, totalCoins = 0;

                for (int p = 0; p < cohort; p++)
                {
                    if (h.Agents[p].FactionId == f.Id)
                    {
                        var sp = states[v].Residents[p];
                        if (sp.Alive && !sp.Departed)
                        {
                            activeCount++;
                            sumCurrentX += sp.X;
                            sumCurrentZ += sp.Z;
                            double hx = habitats[v].Placements[p].ShelterX != 0 ? habitats[v].Placements[p].ShelterX : habitats[v].Placements[p].HomeX;
                            double hz = habitats[v].Placements[p].ShelterZ != 0 ? habitats[v].Placements[p].ShelterZ : habitats[v].Placements[p].HomeZ;
                            sumHomeX += hx;
                            sumHomeZ += hz;
                            totalHealth += sp.Health;
                            totalCoins += sp.Coins;
                        }
                        else
                        {
                            h.Agents[p].FactionId = 0;
                            h.Agents[p].IsFactionLeader = false;
                            h.Agents[p].FactionLoyalty = 0;
                            h.Agents[p].FactionRank = 0;
                        }
                    }
                }

                if (activeCount == 0)
                {
                    DissolveFaction(v, fi, ref f, cohort);
                    continue;
                }

                if (f.Leader < 0 || !states[v].Residents[f.Leader].Alive || states[v].Residents[f.Leader].Departed)
                {
                    int newLeader = -1;
                    double bestPower = -1;
                    for (int p = 0; p < cohort; p++)
                    {
                        if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive && !states[v].Residents[p].Departed)
                        {
                            double power = states[v].Residents[p].Health + villageProfiles[v][p].Endurance;
                            if (power > bestPower)
                            {
                                bestPower = power;
                                newLeader = p;
                            }
                        }
                    }
                    if (newLeader >= 0)
                    {
                        f.Leader = newLeader;
                        h.Agents[newLeader].IsFactionLeader = true;
                    }
                }

                // Appoint Warehouse Guard (highest endurance/loyalty living member; leader if solo)
                int guardIndex = f.Leader;
                double bestGuardScore = -1;
                for (int p = 0; p < cohort; p++)
                {
                    if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive && !states[v].Residents[p].Departed)
                    {
                        double gScore = villageProfiles[v][p].Endurance * 0.5 + h.Agents[p].FactionLoyalty * 0.3 + (villageProfiles[v][p].Secrecy * 0.2);
                        if (p != f.Leader && gScore > bestGuardScore)
                        {
                            bestGuardScore = gScore;
                            guardIndex = p;
                        }
                    }
                }
                f.WarehouseGuard = guardIndex;
                f.HasWarehouse = true;
                f.TributeDemanded = (f.Kind == FactionKind.SyndicateGang ? 1.0 : 0.0);

                // Assign Rank Tiers: Rank 2 = Boss/Leader, Rank 1 = Lieutenant/Guard, Rank 0 = Soldier/Member
                for (int p = 0; p < cohort; p++)
                {
                    if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive)
                    {
                        if (p == f.Leader) h.Agents[p].FactionRank = 2;
                        else if (p == f.WarehouseGuard) h.Agents[p].FactionRank = 1;
                        else h.Agents[p].FactionRank = 0;
                    }
                }

                // A faction requires at least 2 members. After a grace period, solo factions dissolve
                if (activeCount < 2 && minute > f.FormedMinute + 360.0)
                {
                    for (int p = 0; p < cohort; p++)
                    {
                        if (h.Agents[p].FactionId == f.Id)
                        {
                            h.Agents[p].FactionId = 0;
                            h.Agents[p].IsFactionLeader = false;
                            h.Agents[p].FactionLoyalty = 0;
                            h.Agents[p].FactionRank = 0;
                        }
                    }
                    DissolveFaction(v, fi, ref f, cohort);
                    continue;
                }

                // Calculate Center anchored on member private dwellings
                double weightMembers = activeCount * 3.0;
                double cxSum = sumHomeX * 2.0 + sumCurrentX;
                double czSum = sumHomeZ * 2.0 + sumCurrentZ;

                if (f.TerritoryResource >= 0 && f.TerritoryResource < sites.Length)
                {
                    var res = sites[f.TerritoryResource];
                    cxSum += res.X * 2.0;
                    czSum += res.Z * 2.0;
                    weightMembers += 2.0;
                }
                f.CenterX = cxSum / weightMembers;
                f.CenterZ = czSum / weightMembers;

                // Faction internal focal structures: Public Council Hall, Private Market, Guarded Warehouse
                f.CouncilX = f.CenterX + 2.2;
                f.CouncilZ = f.CenterZ + 2.5;
                f.MarketX = f.CenterX + 3.2;
                f.MarketZ = f.CenterZ - 2.2;
                f.WarehouseX = f.CenterX - 3.2;
                f.WarehouseZ = f.CenterZ + 1.4;

                // Determine Radius encompassing all member homes, council, market, warehouse, and current positions
                double maxDist = 0;
                for (int p = 0; p < cohort; p++)
                {
                    if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive)
                    {
                        double dCurr = Distance(f.CenterX, f.CenterZ, states[v].Residents[p].X, states[v].Residents[p].Z);
                        if (dCurr > maxDist) maxDist = dCurr;

                        double hx = habitats[v].Placements[p].ShelterX != 0 ? habitats[v].Placements[p].ShelterX : habitats[v].Placements[p].HomeX;
                        double hz = habitats[v].Placements[p].ShelterZ != 0 ? habitats[v].Placements[p].ShelterZ : habitats[v].Placements[p].HomeZ;
                        double dHome = Distance(f.CenterX, f.CenterZ, hx, hz);
                        if (dHome > maxDist) maxDist = dHome;
                    }
                }
                double dCouncil = Distance(f.CenterX, f.CenterZ, f.CouncilX, f.CouncilZ);
                if (dCouncil > maxDist) maxDist = dCouncil;
                double dMarket = Distance(f.CenterX, f.CenterZ, f.MarketX, f.MarketZ);
                if (dMarket > maxDist) maxDist = dMarket;
                double dWarehouse = Distance(f.CenterX, f.CenterZ, f.WarehouseX, f.WarehouseZ);
                if (dWarehouse > maxDist) maxDist = dWarehouse;

                f.Radius = Math.Clamp(Math.Max(12.0, maxDist + 4.5), 14.0, 48.0);
                f.MemberCount = activeCount;
                f.Influence = Math.Clamp(activeCount * 18.0 + (totalHealth / activeCount) * 0.2 + Math.Min(30.0, totalCoins * 1.5), 15.0, 100.0);

                h.Factions[fi] = f;
            }

            // Strictly Non-Overlapping Territories: Pairwise Contested Zone Resolution
            // Territory boundaries NEVER overlap; contested space goes to the faction with higher Influence
            for (int i = 0; i < h.Factions.Length; i++)
            {
                if (h.Factions[i].Id <= 0 || h.Factions[i].MemberCount < 1) continue;
                for (int j = i + 1; j < h.Factions.Length; j++)
                {
                    if (h.Factions[j].Id <= 0 || h.Factions[j].MemberCount < 1) continue;

                    double dist = Distance(h.Factions[i].CenterX, h.Factions[i].CenterZ, h.Factions[j].CenterX, h.Factions[j].CenterZ);
                    double minSep = 3.0; // Guaranteed physical buffer between distinct territories
                    if (dist < h.Factions[i].Radius + h.Factions[j].Radius + minSep)
                    {
                        // Overlap contested! Higher influence takes precedence
                        int domIdx = h.Factions[i].Influence >= h.Factions[j].Influence ? i : j;
                        int yldIdx = h.Factions[i].Influence >= h.Factions[j].Influence ? j : i;

                        var dom = h.Factions[domIdx];
                        var yld = h.Factions[yldIdx];

                        double dx = yld.CenterX - dom.CenterX;
                        double dz = yld.CenterZ - dom.CenterZ;
                        double len = Math.Sqrt(dx * dx + dz * dz);
                        if (len < 0.001) { dx = 1.0; dz = 0.0; len = 1.0; }
                        double ux = dx / len;
                        double uz = dz / len;

                        double reqDist = dom.Radius + 8.0;
                        if (len < reqDist)
                        {
                            yld.CenterX = dom.CenterX + ux * (reqDist + 2.0);
                            yld.CenterZ = dom.CenterZ + uz * (reqDist + 2.0);
                            len = reqDist + 2.0;

                            yld.CouncilX = yld.CenterX + 2.0;
                            yld.CouncilZ = yld.CenterZ + 2.2;
                            yld.MarketX = yld.CenterX + 2.8;
                            yld.MarketZ = yld.CenterZ - 2.0;
                            yld.WarehouseX = yld.CenterX - 2.8;
                            yld.WarehouseZ = yld.CenterZ + 1.2;
                        }

                        // Shrink yielding radius so borders never intersect
                        double allowedR = len - dom.Radius - minSep;
                        yld.Radius = Math.Max(7.0, Math.Min(yld.Radius, allowedR));

                        h.Factions[domIdx] = dom;
                        h.Factions[yldIdx] = yld;
                    }
                }
            }

            // Warehouse Supply Pooling & Communal vs. Tiered Gang Distribution
            for (int fi = 0; fi < h.Factions.Length; fi++)
            {
                if (h.Factions[fi].Id <= 0 || h.Factions[fi].MemberCount < 1) continue;
                var f = h.Factions[fi];

                // Members deposit excess provisions into faction warehouse
                for (int p = 0; p < cohort; p++)
                {
                    if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive)
                    {
                        var sp = states[v].Residents[p];
                        if (sp.Food > 1.2)
                        {
                            f.WarehouseFood = Math.Min(100.0, f.WarehouseFood + 0.15);
                            sp.Food -= 0.15;
                        }
                        if (sp.Water > 1.2)
                        {
                            f.WarehouseWater = Math.Min(100.0, f.WarehouseWater + 0.15);
                            sp.Water -= 0.15;
                        }
                    }
                }

                if (f.Kind == FactionKind.SyndicateGang)
                {
                    // Syndicate Gang: Tiered Stratified Distribution
                    // Rank 2 (Boss): 50% top cut of food/water rations
                    if (f.Leader >= 0 && states[v].Residents[f.Leader].Alive)
                    {
                        var boss = states[v].Residents[f.Leader];
                        if (boss.Hunger >= 35.0 && f.WarehouseFood >= 0.5)
                        {
                            f.WarehouseFood -= 0.5;
                            boss.Food = Math.Min(villageProfiles[v][f.Leader].FoodCarryCapacity, boss.Food + 0.5);
                        }
                        if (boss.Thirst >= 35.0 && f.WarehouseWater >= 0.5)
                        {
                            f.WarehouseWater -= 0.5;
                            boss.Water = Math.Min(villageProfiles[v][f.Leader].WaterCarryCapacity, boss.Water + 0.5);
                        }
                    }

                    // Rank 1 (Lieutenant/Guard): 35% middle cut
                    if (f.WarehouseGuard >= 0 && f.WarehouseGuard != f.Leader && states[v].Residents[f.WarehouseGuard].Alive)
                    {
                        var guard = states[v].Residents[f.WarehouseGuard];
                        if (guard.Hunger >= 45.0 && f.WarehouseFood >= 0.7)
                        {
                            f.WarehouseFood -= 0.35;
                            guard.Food = Math.Min(villageProfiles[v][f.WarehouseGuard].FoodCarryCapacity, guard.Food + 0.35);
                        }
                        if (guard.Thirst >= 45.0 && f.WarehouseWater >= 0.7)
                        {
                            f.WarehouseWater -= 0.35;
                            guard.Water = Math.Min(villageProfiles[v][f.WarehouseGuard].WaterCarryCapacity, guard.Water + 0.35);
                        }
                    }

                    // Rank 0 (Soldiers/Grunts): 15% leftover scraps ONLY if warehouse is abundant
                    for (int p = 0; p < cohort; p++)
                    {
                        if (h.Agents[p].FactionId == f.Id && p != f.Leader && p != f.WarehouseGuard && states[v].Residents[p].Alive)
                        {
                            var grunt = states[v].Residents[p];
                            if (grunt.Hunger >= 60.0 && f.WarehouseFood >= 2.5)
                            {
                                f.WarehouseFood -= 0.15;
                                grunt.Food = Math.Min(villageProfiles[v][p].FoodCarryCapacity, grunt.Food + 0.15);
                            }
                            if (grunt.Thirst >= 60.0 && f.WarehouseWater >= 2.5)
                            {
                                f.WarehouseWater -= 0.15;
                                grunt.Water = Math.Min(villageProfiles[v][p].WaterCarryCapacity, grunt.Water + 0.15);
                            }
                        }
                    }
                }
                else
                {
                    // Communal Factions (Commune, Merchant Guild, Defense League, Rebel Party, Outcast Clan):
                    // Equal and equitable distribution based on need from guarded communal storehouse
                    for (int p = 0; p < cohort; p++)
                    {
                        if (h.Agents[p].FactionId == f.Id && states[v].Residents[p].Alive)
                        {
                            var sp = states[v].Residents[p];
                            if (sp.Hunger >= 50.0 && f.WarehouseFood >= 0.4)
                            {
                                f.WarehouseFood -= 0.4;
                                sp.Food = Math.Min(villageProfiles[v][p].FoodCarryCapacity, sp.Food + 0.4);
                            }
                            if (sp.Thirst >= 50.0 && f.WarehouseWater >= 0.4)
                            {
                                f.WarehouseWater -= 0.4;
                                sp.Water = Math.Min(villageProfiles[v][p].WaterCarryCapacity, sp.Water + 0.4);
                            }
                        }
                    }
                }

                h.Factions[fi] = f;
            }

            // Territorial Jurisdiction: Treatment of Non-Members Residing Inside Faction Turf
            for (int p = 0; p < cohort; p++)
            {
                var sp = states[v].Residents[p];
                var ap = h.Agents[p];
                if (!sp.Alive || sp.Departed) continue;

                int enclosingFactionId = 0;
                double closestDist = 1e9;
                for (int fi = 0; fi < h.Factions.Length; fi++)
                {
                    if (h.Factions[fi].Id <= 0 || h.Factions[fi].MemberCount < 1) continue;
                    double d = Distance(sp.X, sp.Z, h.Factions[fi].CenterX, h.Factions[fi].CenterZ);
                    if (d <= h.Factions[fi].Radius && d < closestDist)
                    {
                        closestDist = d;
                        enclosingFactionId = h.Factions[fi].Id;
                    }
                }
                ap.ResidingTerritoryFactionId = enclosingFactionId;

                // Non-member residing inside territory: treated according to territorial law without forced membership
                if (enclosingFactionId > 0 && ap.FactionId != enclosingFactionId)
                {
                    int facIdx = -1;
                    for (int fci = 0; fci < h.Factions.Length; fci++)
                    {
                        if (h.Factions[fci].Id == enclosingFactionId)
                        {
                            facIdx = fci;
                            break;
                        }
                    }
                    if (facIdx >= 0)
                    {
                        var f = h.Factions[facIdx];
                        switch (f.Kind)
                        {
                            case FactionKind.SyndicateGang:
                                // Protection racket extortion: periodic tribute demand
                                if (minute >= ap.LastTributePaidMinute + 180.0)
                                {
                                    ap.LastTributePaidMinute = minute;
                                    if (sp.Coins >= 1.0)
                                    {
                                        sp.Coins -= 1.0;
                                        // Stratified gang tribute distribution: Boss 50%, Guard 35%, Stash 15%
                                        if (f.Leader >= 0 && states[v].Residents[f.Leader].Alive)
                                            states[v].Residents[f.Leader].Coins += 0.50;
                                        if (f.WarehouseGuard >= 0 && states[v].Residents[f.WarehouseGuard].Alive)
                                            states[v].Residents[f.WarehouseGuard].Coins += 0.35;
                                        f.WarehouseCoins = Math.Min(1000.0, f.WarehouseCoins + 0.15);
                                        Log(v, p, f.Leader, SocialEventKind.TributePaid, SocialReason.Extortion, minute, origin: p, confidence: 100);
                                    }
                                    else if (sp.Food >= 0.35 || sp.Water >= 0.35)
                                    {
                                        if (sp.Food >= 0.35) { sp.Food -= 0.35; f.WarehouseFood = Math.Min(100.0, f.WarehouseFood + 0.35); }
                                        else { sp.Water -= 0.35; f.WarehouseWater = Math.Min(100.0, f.WarehouseWater + 0.35); }
                                        Log(v, p, f.Leader, SocialEventKind.TributePaid, SocialReason.Extortion, minute, origin: p, confidence: 100);
                                    }
                                    else
                                    {
                                        // Non-payment consequences: physical assault and intimidation by enforcers
                                        sp.Health = Math.Min(sp.Health, Math.Max(1.0, sp.Health - 3.5));
                                        if (f.Leader >= 0)
                                        {
                                            ap.Relations[f.Leader].Resentment = Math.Min(100.0, ap.Relations[f.Leader].Resentment + 25.0);
                                            ap.Relations[f.Leader].Trust = Math.Max(0.0, ap.Relations[f.Leader].Trust - 30.0);
                                            Log(v, f.Leader, p, SocialEventKind.Threatened, SocialReason.Extortion, minute, origin: f.Leader, confidence: 100);
                                        }
                                    }
                                    h.Factions[facIdx] = f;
                                }
                                break;

                            case FactionKind.Commune:
                                // Peaceful neighbor relations: mutual respect, voluntary cooperation
                                if (f.Leader >= 0)
                                {
                                    ap.Relations[f.Leader].Trust = Math.Min(100.0, ap.Relations[f.Leader].Trust + 0.02);
                                }
                                break;

                            case FactionKind.MerchantGuild:
                                // Commercial quarter: offered wage labor contract
                                if (ap.ContractKind == LaborContractKind.None && f.Leader >= 0)
                                {
                                    ap.ContractKind = LaborContractKind.WageLabor;
                                    ap.ContractEmployer = f.Leader;
                                    ap.ContractExpires = minute + 360.0;
                                }
                                break;

                            case FactionKind.DefenseLeague:
                                // Town watch perimeter: protected from crime, reduced desperation
                                ap.BetrayalReadiness = Math.Max(0.0, ap.BetrayalReadiness - 0.1);
                                break;

                            case FactionKind.RebelParty:
                                // Revolutionary tax on wealthy non-members
                                if (sp.Coins >= 6.0 && minute >= ap.LastTributePaidMinute + 240.0)
                                {
                                    ap.LastTributePaidMinute = minute;
                                    sp.Coins -= 0.5;
                                    f.WarehouseCoins = Math.Min(1000.0, f.WarehouseCoins + 0.5);
                                    Log(v, p, f.Leader, SocialEventKind.TributePaid, SocialReason.Rebellion, minute, origin: p, confidence: 100);
                                    h.Factions[facIdx] = f;
                                }
                                break;
                        }
                    }
                }
            }

            // 2. Causal Formation of New Factions
            // Crucial: Factions never form at day 0 or during the initial survival struggle.
            // Survivors must establish dwellings, history, relationships, and genuine conflict.
            if (minute < 1440.0 || h.FactionCount >= 6) return;

            // Check what factions currently exist
            bool hasRebels = false;
            bool hasGang = false;
            bool hasGuild = false;
            bool hasWatch = false;
            bool hasCommune = false;
            bool hasOutcasts = false;

            for (int fi = 0; fi < h.Factions.Length; fi++)
            {
                if (h.Factions[fi].Id <= 0) continue;
                var k = h.Factions[fi].Kind;
                if (k == FactionKind.RebelParty) hasRebels = true;
                else if (k == FactionKind.SyndicateGang) hasGang = true;
                else if (k == FactionKind.MerchantGuild) hasGuild = true;
                else if (k == FactionKind.DefenseLeague) hasWatch = true;
                else if (k == FactionKind.Commune) hasCommune = true;
                else if (k == FactionKind.OutcastClan) hasOutcasts = true;
            }

            // A. Rebel Party (Purple Violet - ColorIndex 4): Forms when warehouse locked or extreme inequality/resentment
            if (!hasRebels && (states[v].WarehouseLocked || states[v].WarehouseResentment >= 60.0 || states[v].RevoltActive))
            {
                int rebelLeader = -1;
                double highestResentment = 35.0;
                for (int p = 0; p < cohort; p++)
                {
                    var sp = states[v].Residents[p]; var ap = h.Agents[p];
                    if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                    if (ap.WarehouseResentment > highestResentment || sp.Action == SurvivalAction.Revolting)
                    {
                        highestResentment = Math.Max(highestResentment, ap.WarehouseResentment);
                        rebelLeader = p;
                    }
                }

                if (rebelLeader >= 0)
                {
                    int memberCount = 0;
                    for (int p = 0; p < cohort; p++)
                    {
                        var sp = states[v].Residents[p]; var ap = h.Agents[p];
                        if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                        if (p == rebelLeader || ap.WarehouseResentment >= 25.0 || sp.Hunger >= 50.0 || sp.Action == SurvivalAction.Revolting)
                            memberCount++;
                    }

                    if (memberCount >= 2)
                    {
                        int freeSlot = FindFreeFactionSlot(v);
                        if (freeSlot >= 0)
                        {
                            int newId = h.NextFactionId++;
                            double rcx = habitats[v].MarketX != 0 ? habitats[v].MarketX : states[v].Residents[rebelLeader].X;
                            double rcz = habitats[v].MarketZ != 0 ? habitats[v].MarketZ : states[v].Residents[rebelLeader].Z;
                            var f = new FactionState
                            {
                                Id = newId,
                                Kind = FactionKind.RebelParty,
                                Leader = rebelLeader,
                                ColorIndex = 4,
                                CenterX = rcx,
                                CenterZ = rcz,
                                Radius = 18.0,
                                Influence = 65.0,
                                MemberCount = 0,
                                FormedMinute = minute,
                                TerritoryResource = -1,
                                CouncilX = rcx + 2.0,
                                CouncilZ = rcz + 2.4,
                                MarketX = rcx + 3.0,
                                MarketZ = rcz - 2.2,
                                WarehouseX = rcx - 3.2,
                                WarehouseZ = rcz + 1.2,
                                HasWarehouse = true,
                                WarehouseGuard = rebelLeader,
                                TributeDemanded = 0.0
                            };
                            for (int p = 0; p < cohort; p++)
                            {
                                var sp = states[v].Residents[p]; var ap = h.Agents[p];
                                if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                                if (p == rebelLeader || ap.WarehouseResentment >= 25.0 || sp.Hunger >= 50.0 || sp.Action == SurvivalAction.Revolting)
                                {
                                    ap.FactionId = newId;
                                    ap.IsFactionLeader = (p == rebelLeader);
                                    ap.FactionLoyalty = 80.0;
                                    ap.FactionRank = (p == rebelLeader ? 2 : 0);
                                    f.MemberCount++;
                                }
                            }
                            h.Factions[freeSlot] = f;
                            h.FactionCount++;
                            Log(v, rebelLeader, -1, SocialEventKind.FactionFormed, SocialReason.Rebellion, minute, origin: rebelLeader, confidence: 100);
                            return;
                        }
                    }
                }
            }

            // B. Syndicate Gang (Crimson Red - ColorIndex 0): Forms when aggressive, secretive criminals extort or exploit
            if (!hasGang)
            {
                int gangLeader = -1;
                double maxTension = 40.0;
                for (int p = 0; p < cohort; p++)
                {
                    var sp = states[v].Residents[p]; var ap = h.Agents[p];
                    if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                    double tension = ap.BetrayalReadiness + (ap.ContractKind == LaborContractKind.ExploitedLabor ? 35.0 : 0.0) + (villageProfiles[v][p].Secrecy > 50 ? 25.0 : 0.0);
                    if (tension > maxTension)
                    {
                        maxTension = tension;
                        gangLeader = p;
                    }
                }

                if (gangLeader >= 0)
                {
                    int gangCount = 0;
                    for (int p = 0; p < cohort; p++)
                    {
                        var sp = states[v].Residents[p]; var ap = h.Agents[p];
                        if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                        if (p == gangLeader || ap.ContractKind == LaborContractKind.ExploitedLabor || (villageProfiles[v][p].Cooperation < 45 && ap.Relations[gangLeader].Trust >= 40))
                            gangCount++;
                    }

                    if (gangCount >= 2)
                    {
                        int freeSlot = FindFreeFactionSlot(v);
                        if (freeSlot >= 0)
                        {
                            int newId = h.NextFactionId++;
                            double gcx = states[v].Residents[gangLeader].X;
                            double gcz = states[v].Residents[gangLeader].Z;
                            var f = new FactionState
                            {
                                Id = newId,
                                Kind = FactionKind.SyndicateGang,
                                Leader = gangLeader,
                                ColorIndex = 0,
                                CenterX = gcx,
                                CenterZ = gcz,
                                Radius = 16.0,
                                Influence = 55.0,
                                MemberCount = 0,
                                FormedMinute = minute,
                                TerritoryResource = h.Agents[gangLeader].ClaimedResource,
                                CouncilX = gcx + 2.0,
                                CouncilZ = gcz + 2.4,
                                MarketX = gcx + 3.0,
                                MarketZ = gcz - 2.2,
                                WarehouseX = gcx - 3.2,
                                WarehouseZ = gcz + 1.2,
                                HasWarehouse = true,
                                WarehouseGuard = gangLeader,
                                TributeDemanded = 1.0
                            };
                            for (int p = 0; p < cohort; p++)
                            {
                                var sp = states[v].Residents[p]; var ap = h.Agents[p];
                                if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                                if (p == gangLeader || ap.ContractKind == LaborContractKind.ExploitedLabor || (villageProfiles[v][p].Cooperation < 45 && ap.Relations[gangLeader].Trust >= 40))
                                {
                                    ap.FactionId = newId;
                                    ap.IsFactionLeader = (p == gangLeader);
                                    ap.FactionLoyalty = 75.0;
                                    ap.FactionRank = (p == gangLeader ? 2 : 0);
                                    f.MemberCount++;
                                }
                            }
                            h.Factions[freeSlot] = f;
                            h.FactionCount++;
                            Log(v, gangLeader, -1, SocialEventKind.FactionFormed, SocialReason.Rebellion, minute, resource: f.TerritoryResource, origin: gangLeader, confidence: 100);
                            return;
                        }
                    }
                }
            }

            // C. Merchant Guild (Gold Amber - ColorIndex 2): Forms when a wealthy trader employs workers and monetizes trade
            if (!hasGuild)
            {
                for (int p = 0; p < cohort; p++)
                {
                    var sp = states[v].Residents[p]; var ap = h.Agents[p];
                    if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                    if (sp.Coins >= 8.0 && (ap.EmployeeCount >= 1 || ap.OwnedResource >= 0) && sp.CurrentShelter >= ShelterKind.Bedroll)
                    {
                        int guildCount = 1;
                        for (int ei = 0; ei < ap.EmployeeCount; ei++)
                        {
                            int emp = ap.Employees[ei];
                            if (emp >= 0 && emp < cohort && states[v].Residents[emp].Alive && !states[v].Residents[emp].Departed && h.Agents[emp].FactionId == 0 && h.Agents[emp].ContractKind != LaborContractKind.None && (h.Agents[emp].ContractEmployer == p || h.Agents[emp].EmployerAgent == p) && minute < h.Agents[emp].ContractExpires)
                                guildCount++;
                        }

                        if (guildCount >= 2)
                        {
                            int freeSlot = FindFreeFactionSlot(v);
                            if (freeSlot >= 0)
                            {
                                int newId = h.NextFactionId++;
                                int resIndex = ap.OwnedResource >= 0 ? ap.OwnedResource : ap.ClaimedResource;
                                double cx = resIndex >= 0 && resIndex < sites.Length ? sites[resIndex].X : habitats[v].MarketX != 0 ? habitats[v].MarketX : sp.X;
                                double cz = resIndex >= 0 && resIndex < sites.Length ? sites[resIndex].Z : habitats[v].MarketZ != 0 ? habitats[v].MarketZ : sp.Z;

                                var f = new FactionState
                                {
                                    Id = newId,
                                    Kind = FactionKind.MerchantGuild,
                                    Leader = p,
                                    ColorIndex = 2,
                                    CenterX = cx,
                                    CenterZ = cz,
                                    Radius = 20.0,
                                    Influence = 70.0,
                                    MemberCount = 1,
                                    FormedMinute = minute,
                                    TerritoryResource = resIndex,
                                    CouncilX = cx + 2.0,
                                    CouncilZ = cz + 2.4,
                                    MarketX = cx + 3.0,
                                    MarketZ = cz - 2.2,
                                    WarehouseX = cx - 3.2,
                                    WarehouseZ = cz + 1.2,
                                    HasWarehouse = true,
                                    WarehouseGuard = p,
                                    TributeDemanded = 0.0
                                };
                                ap.FactionId = newId;
                                ap.IsFactionLeader = true;
                                ap.FactionLoyalty = 90.0;
                                ap.FactionRank = 2;

                                for (int ei = 0; ei < ap.EmployeeCount; ei++)
                                {
                                    int emp = ap.Employees[ei];
                                    if (emp >= 0 && emp < cohort && states[v].Residents[emp].Alive && !states[v].Residents[emp].Departed && h.Agents[emp].FactionId == 0 && h.Agents[emp].ContractKind != LaborContractKind.None && (h.Agents[emp].ContractEmployer == p || h.Agents[emp].EmployerAgent == p) && minute < h.Agents[emp].ContractExpires)
                                    {
                                        h.Agents[emp].FactionId = newId;
                                        h.Agents[emp].IsFactionLeader = false;
                                        h.Agents[emp].FactionLoyalty = 65.0;
                                        h.Agents[emp].FactionRank = 0;
                                        f.MemberCount++;
                                    }
                                }
                                h.Factions[freeSlot] = f;
                                h.FactionCount++;
                                Log(v, p, -1, SocialEventKind.FactionFormed, SocialReason.Barter, minute, resource: resIndex, origin: p, confidence: 100);
                                return;
                            }
                        }
                    }
                }
            }

            // D. Defense League / Town Watch (Royal Blue - ColorIndex 3): Forms when crime, threats, or corpses endanger town
            if (!hasWatch)
            {
                bool threatPresent = hasGang;
                if (!threatPresent)
                {
                    for (int p = 0; p < cohort; p++)
                    {
                        var ap = h.Agents[p];
                        for (int q = 0; q < cohort; q++)
                        {
                            if (ap.Relations[q].CorpseSeen) { threatPresent = true; break; }
                        }
                        if (threatPresent) break;
                    }
                }

                if (threatPresent)
                {
                    int watchLeader = -1;
                    double bestScore = 45.0;
                    for (int p = 0; p < cohort; p++)
                    {
                        var sp = states[v].Residents[p]; var ap = h.Agents[p];
                        if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                        double score = villageProfiles[v][p].Endurance * 0.4 + villageProfiles[v][p].Cooperation * 0.4 + sp.Health * 0.2;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            watchLeader = p;
                        }
                    }

                    if (watchLeader >= 0)
                    {
                        int watchCount = 1;
                        for (int q = 0; q < cohort; q++)
                        {
                            if (q == watchLeader) continue;
                            var sq = states[v].Residents[q]; var aq = h.Agents[q];
                            if (!sq.Alive || sq.Departed || aq.FactionId > 0 || villageProfiles[v][q].Cooperation < 40) continue;
                            if (h.Agents[watchLeader].Relations[q].Trust >= 45 && aq.Relations[watchLeader].Trust >= 45)
                                watchCount++;
                        }

                        if (watchCount >= 2)
                        {
                            int freeSlot = FindFreeFactionSlot(v);
                            if (freeSlot >= 0)
                            {
                                int newId = h.NextFactionId++;
                                double wcx = habitats[v].MarketX != 0 ? habitats[v].MarketX : states[v].Residents[watchLeader].X;
                                double wcz = habitats[v].MarketZ != 0 ? habitats[v].MarketZ : states[v].Residents[watchLeader].Z;
                                var f = new FactionState
                                {
                                    Id = newId,
                                    Kind = FactionKind.DefenseLeague,
                                    Leader = watchLeader,
                                    ColorIndex = 3,
                                    CenterX = wcx,
                                    CenterZ = wcz,
                                    Radius = 22.0,
                                    Influence = 65.0,
                                    MemberCount = 1,
                                    FormedMinute = minute,
                                    TerritoryResource = -1,
                                    CouncilX = wcx + 2.0,
                                    CouncilZ = wcz + 2.4,
                                    MarketX = wcx + 3.0,
                                    MarketZ = wcz - 2.2,
                                    WarehouseX = wcx - 3.2,
                                    WarehouseZ = wcz + 1.2,
                                    HasWarehouse = true,
                                    WarehouseGuard = watchLeader,
                                    TributeDemanded = 0.0
                                };
                                h.Agents[watchLeader].FactionId = newId;
                                h.Agents[watchLeader].IsFactionLeader = true;
                                h.Agents[watchLeader].FactionLoyalty = 85.0;
                                h.Agents[watchLeader].FactionRank = 2;

                                for (int q = 0; q < states[v].Residents.Length; q++)
                                {
                                    if (q == watchLeader) continue;
                                    var sq = states[v].Residents[q]; var aq = h.Agents[q];
                                    if (!sq.Alive || sq.Departed || aq.FactionId > 0 || villageProfiles[v][q].Cooperation < 40) continue;
                                    if (h.Agents[watchLeader].Relations[q].Trust >= 45 && aq.Relations[watchLeader].Trust >= 45)
                                    {
                                        aq.FactionId = newId;
                                        aq.IsFactionLeader = false;
                                        aq.FactionLoyalty = 75.0;
                                        aq.FactionRank = 0;
                                        f.MemberCount++;
                                    }
                                }
                                h.Factions[freeSlot] = f;
                                h.FactionCount++;
                                Log(v, watchLeader, -1, SocialEventKind.FactionFormed, SocialReason.Promise, minute, origin: watchLeader, confidence: 100);
                                return;
                            }
                        }
                    }
                }
            }

            // E. Outcast Clan (Turquoise Cyan - ColorIndex 5): Forms when marginalized rough sleepers coalesce on the periphery
            if (!hasOutcasts)
            {
                int outcastLeader = -1;
                for (int p = 0; p < cohort; p++)
                {
                    var sp = states[v].Residents[p]; var ap = h.Agents[p];
                    if (!sp.Alive || sp.Departed || ap.FactionId > 0) continue;
                    if (sp.CurrentShelter == ShelterKind.RoughGround && villageProfiles[v][p].Sociability < 40)
                    {
                        double distCenter = Distance(sp.X, sp.Z, habitats[v].MarketX, habitats[v].MarketZ);
                        if (distCenter >= 25.0)
                        {
                            outcastLeader = p;
                            break;
                        }
                    }
                }

                if (outcastLeader >= 0)
                {
                    int clanCount = 1;
                    for (int q = 0; q < cohort; q++)
                    {
                        if (q == outcastLeader) continue;
                        var sq = states[v].Residents[q]; var aq = h.Agents[q];
                        if (!sq.Alive || sq.Departed || aq.FactionId > 0) continue;
                        if (sq.CurrentShelter == ShelterKind.RoughGround && villageProfiles[v][q].Endurance >= 45)
                            clanCount++;
                    }

                    if (clanCount >= 2)
                    {
                        int freeSlot = FindFreeFactionSlot(v);
                        if (freeSlot >= 0)
                        {
                            int newId = h.NextFactionId++;
                            double ocx = states[v].Residents[outcastLeader].X;
                            double ocz = states[v].Residents[outcastLeader].Z;
                            var f = new FactionState
                            {
                                Id = newId,
                                Kind = FactionKind.OutcastClan,
                                Leader = outcastLeader,
                                ColorIndex = 5,
                                CenterX = ocx,
                                CenterZ = ocz,
                                Radius = 18.0,
                                Influence = 45.0,
                                MemberCount = 1,
                                FormedMinute = minute,
                                TerritoryResource = -1,
                                CouncilX = ocx + 2.0,
                                CouncilZ = ocz + 2.4,
                                MarketX = ocx + 3.0,
                                MarketZ = ocz - 2.2,
                                WarehouseX = ocx - 3.2,
                                WarehouseZ = ocz + 1.2,
                                HasWarehouse = true,
                                WarehouseGuard = outcastLeader,
                                TributeDemanded = 0.0
                            };
                            h.Agents[outcastLeader].FactionId = newId;
                            h.Agents[outcastLeader].IsFactionLeader = true;
                            h.Agents[outcastLeader].FactionLoyalty = 70.0;
                            h.Agents[outcastLeader].FactionRank = 2;

                            for (int q = 0; q < cohort; q++)
                            {
                                if (q == outcastLeader) continue;
                                var sq = states[v].Residents[q]; var aq = h.Agents[q];
                                if (!sq.Alive || sq.Departed || aq.FactionId > 0) continue;
                                if (sq.CurrentShelter == ShelterKind.RoughGround && villageProfiles[v][q].Endurance >= 45)
                                {
                                    aq.FactionId = newId;
                                    aq.IsFactionLeader = false;
                                    aq.FactionLoyalty = 65.0;
                                    aq.FactionRank = 0;
                                    f.MemberCount++;
                                }
                            }
                            h.Factions[freeSlot] = f;
                            h.FactionCount++;
                            Log(v, outcastLeader, -1, SocialEventKind.FactionFormed, SocialReason.Need, minute, origin: outcastLeader, confidence: 100);
                            return;
                        }
                    }
                }
            }

            // F. Emerald Commune (Emerald Green - ColorIndex 1): Forms when truly cooperative survivors build shared life with high mutual trust
            if (!hasCommune)
            {
                for (int p = 0; p < cohort; p++)
                {
                    var sp = states[v].Residents[p]; var ap = h.Agents[p];
                    if (!sp.Alive || sp.Departed || ap.FactionId > 0 || villageProfiles[v][p].Cooperation < 55 || villageProfiles[v][p].Generosity < 50) continue;
                    if (sp.CurrentShelter < ShelterKind.Bedroll) continue; // Must have built a dwelling, not sleeping in rough dirt

                    int coopCount = 1;
                    for (int q = p + 1; q < cohort; q++)
                    {
                        var sq = states[v].Residents[q]; var aq = h.Agents[q];
                        if (!sq.Alive || sq.Departed || aq.FactionId > 0 || villageProfiles[v][q].Cooperation < 50) continue;
                        // Mutual high trust and direct relationship between p and q specifically
                        bool mutualTrust = ap.Relations[q].Trust >= 60 && aq.Relations[p].Trust >= 60;
                        bool directBond = ap.PactPartner == q ||
                            (ap.ContractKind == LaborContractKind.FairCooperation && ap.ContractEmployer == q) ||
                            (aq.ContractKind == LaborContractKind.FairCooperation && aq.ContractEmployer == p);

                        if (mutualTrust && directBond)
                            coopCount++;
                    }

                    if (coopCount >= 2) // Leader + at least 1 verified close mutual partner
                    {
                        int freeSlot = FindFreeFactionSlot(v);
                        if (freeSlot >= 0)
                        {
                            int newId = h.NextFactionId++;
                            int sharedRes = ap.AnchoredFoodResource >= 0 ? ap.AnchoredFoodResource : ap.AnchoredWaterResource >= 0 ? ap.AnchoredWaterResource : ap.ClaimedResource;
                            double cx = sp.X, cz = sp.Z;
                            if (sharedRes >= 0 && sharedRes < sites.Length) { cx = sites[sharedRes].X; cz = sites[sharedRes].Z; }

                            var f = new FactionState
                            {
                                Id = newId,
                                Kind = FactionKind.Commune,
                                Leader = p,
                                ColorIndex = 1,
                                CenterX = cx,
                                CenterZ = cz,
                                Radius = 18.0,
                                Influence = 60.0,
                                MemberCount = 1,
                                FormedMinute = minute,
                                TerritoryResource = sharedRes,
                                CouncilX = cx + 2.0,
                                CouncilZ = cz + 2.4,
                                MarketX = cx + 3.0,
                                MarketZ = cz - 2.2,
                                WarehouseX = cx - 3.2,
                                WarehouseZ = cz + 1.2,
                                HasWarehouse = true,
                                WarehouseGuard = p,
                                TributeDemanded = 0.0
                            };
                            ap.FactionId = newId;
                            ap.IsFactionLeader = true;
                            ap.FactionLoyalty = 85.0;
                            ap.FactionRank = 2;

                            for (int q = 0; q < cohort; q++)
                            {
                                if (q == p) continue;
                                var sq = states[v].Residents[q]; var aq = h.Agents[q];
                                if (!sq.Alive || sq.Departed || aq.FactionId > 0 || villageProfiles[v][q].Cooperation < 50) continue;
                                bool mutualTrust = ap.Relations[q].Trust >= 60 && aq.Relations[p].Trust >= 60;
                                bool directBond = ap.PactPartner == q ||
                                    (ap.ContractKind == LaborContractKind.FairCooperation && ap.ContractEmployer == q) ||
                                    (aq.ContractKind == LaborContractKind.FairCooperation && aq.ContractEmployer == p);

                                if (mutualTrust && directBond)
                                {
                                    aq.FactionId = newId;
                                    aq.IsFactionLeader = false;
                                    aq.FactionLoyalty = 80.0;
                                    aq.FactionRank = 0;
                                    f.MemberCount++;
                                }
                            }
                            h.Factions[freeSlot] = f;
                            h.FactionCount++;
                            Log(v, p, -1, SocialEventKind.FactionFormed, SocialReason.Relief, minute, resource: sharedRes, origin: p, confidence: 100);
                            return;
                        }
                    }
                }
            }
        }
        void ObserveResource(int v,int p,int r,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];var k=a.Knowledge[r];double stock=social[v].Stock[r];bool first=k.Evidence==EvidenceKind.Unknown;bool wasReport=k.Evidence==EvidenceKind.Hearsay;
            if(first||wasReport||Math.Abs(k.Quantity-stock)>=0.25||(stock<=0.05)!=(k.Quantity<=0.05))k.Revision++;
            if(first)Log(v,p,-1,SocialEventKind.Discovered,SocialReason.Need,minute,r,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
            if(wasReport&&k.Source>=0&&stock>0.05){var rel=a.Relations[k.Source];rel.Credibility=Clamp(rel.Credibility+5,0,100);rel.Trust=Clamp(rel.Trust+3,0,100);Log(v,p,k.Source,SocialEventKind.Corrected,SocialReason.Testimony,minute,r,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);}
            // A depleted pool does not prove its informant lied: quantity can change after a truthful report.
            if(stock<=0.05&&(first||k.Quantity>0.05))
            {
                var h=social[v];bool recentlyLogged=false;
                for(int j=0;j<h.JournalCount;j++){var e=h.Journal[j];if(e.Kind==SocialEventKind.Depleted&&e.Resource==r&&minute-e.Minute<rules.Social.EmptyRevisitMinutes){recentlyLogged=true;break;}}
                if(!recentlyLogged)Log(v,p,-1,SocialEventKind.Depleted,SocialReason.Scarcity,minute,r,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
            }
            k.Evidence=EvidenceKind.Witnessed;k.Source=p;k.Origin=p;k.Hops=0;k.Confidence=100;k.ObservedMinute=minute;k.ReceivedMinute=minute;k.Quantity=stock;
            bool renewable=habitats[v].Resources[r].RenewalPerDay>0;
            k.RetryMinute=(!renewable&&stock<=0.05)?minute+rules.Social.EmptyRevisitMinutes:Math.Max(0,k.RetryMinute>minute?k.RetryMinute:0);
            if(first&&a.PactPartner>=0&&stock>0.05)a.ReturningToPartner=true;
            var siteKind=habitats[v].Resources[r].Kind;
            if(stock>0.05)
            {
                if(siteKind==ResourceKind.Water)
                {
                    if(a.AnchoredWaterResource<0)a.AnchoredWaterResource=r;
                    else if(s.Thirst>60&&a.AnchoredWaterResource!=r)a.AnchoredWaterResource=r;
                    else if(a.AnchoredWaterResource>=0&&(a.Knowledge[a.AnchoredWaterResource].Quantity<=0.05||minute<a.Knowledge[a.AnchoredWaterResource].RetryMinute))a.AnchoredWaterResource=r;
                }
                else
                {
                    if(a.AnchoredFoodResource<0)a.AnchoredFoodResource=r;
                    else if(s.Hunger>60&&a.AnchoredFoodResource!=r)a.AnchoredFoodResource=r;
                    else if(a.AnchoredFoodResource>=0&&(a.Knowledge[a.AnchoredFoodResource].Quantity<=0.05||minute<a.Knowledge[a.AnchoredFoodResource].RetryMinute))a.AnchoredFoodResource=r;
                }
            }
        }
        int KnownResource(int v,int p,ResourceKind kind,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];
            int anchor=kind==ResourceKind.Water?a.AnchoredWaterResource:a.AnchoredFoodResource;
            if(anchor>=0&&anchor<a.Knowledge.Length)
            {
                var ak=a.Knowledge[anchor];
                if(ak.Evidence!=EvidenceKind.Unknown&&ak.Quantity>0.05&&minute>=ak.RetryMinute&&minute>=ak.UnreachableUntil)
                    return anchor;
            }
            int best=-1;double score=double.NegativeInfinity;
            for(int r=0;r<a.Knowledge.Length;r++)
            {
                var k=a.Knowledge[r];var site=habitats[v].Resources[r];if(k.Evidence==EvidenceKind.Unknown||site.Kind!=kind||minute<k.RetryMinute||minute<k.UnreachableUntil||k.Quantity<=0.05)continue;
                double confidence=k.Confidence*Math.Exp(-Math.Max(0,minute-k.ObservedMinute)/(rules.Social.MemoryHours*60));if(confidence<15+villageProfiles[v][p].Prudence*.15)continue;
                double value=confidence-Distance(s.X,s.Z,site.X,site.Z)*.5;if(value>score){score=value;best=r;}
            }
            if(best<0)
            {
                double bestDist=double.PositiveInfinity;
                for(int r=0;r<a.Knowledge.Length;r++)
                {
                    var k=a.Knowledge[r];var site=habitats[v].Resources[r];
                    if(k.Evidence==EvidenceKind.Unknown||site.Kind!=kind||site.RenewalPerDay<=0||minute<k.UnreachableUntil)continue;
                    double dist=Distance(s.X,s.Z,site.X,site.Z);
                    if(dist<bestDist){bestDist=dist;best=r;}
                }
            }
            return best;
        }
        int PreferredResource(int v,int p,double minute)
        {
            var s=states[v].Residents[p];int water=NeedsSupply(v,p,ResourceKind.Water)?KnownResource(v,p,ResourceKind.Water,minute):-1,food=NeedsSupply(v,p,ResourceKind.Food)?KnownResource(v,p,ResourceKind.Food,minute):-1;
            if(water<0)return food;if(food<0)return water;return s.Thirst*1.5>=s.Hunger?water:food;
        }
        void SetSocialDestination(int v,int p,SurvivalAction action,double x,double z,double minute,int resource=-1)
        {
            var a=social[v].Agents[p];var grid=habitats[v].Navigation;
            if(resource>=0&&(action==SurvivalAction.ToWater||action==SurvivalAction.ToFood))
            {
                double angle=((p*1.047197)%6.283185);
                double ox=x+Math.Cos(angle)*1.0;
                double oz=z+Math.Sin(angle)*1.0;
                int c=grid!=null?grid.Cell(ox,oz):-1;
                if(grid!=null&&grid.ValidCell(c)){x=grid.X(c);z=grid.Z(c);}
                else if(grid!=null)
                {
                    int bestCell=-1;double bestDist=double.PositiveInfinity;
                    int cx=(int)Math.Round((x-grid.OriginX)/grid.CellSize),cz=(int)Math.Round((z-grid.OriginZ)/grid.CellSize);
                    for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++)
                    {
                        int nx=cx+dx,nz=cz+dz;
                        if(nx>=0&&nz>=0&&nx<grid.Width&&nz<grid.Height)
                        {
                            int cand=nz*grid.Width+nx;
                            if(grid.ValidCell(cand)){double d=Math.Abs(dx)+Math.Abs(dz);if(d<bestDist){bestDist=d;bestCell=cand;}}
                        }
                    }
                    if(bestCell>=0){x=grid.X(bestCell);z=grid.Z(bestCell);}
                }
            }
            // Re-evaluating the same goal is not a new journey. Keep the route, wait timer
            // and progress deadline so migration/work decisions cannot restart A* every tick.
            if(states[v].Residents[p].Action==action&&a.TargetResource==resource&&
                grid.Cell(a.DestinationX,a.DestinationZ)==grid.Cell(x,z))return;
            a.DestinationX=x;a.DestinationZ=z;a.TargetResource=resource;a.GoalDeadline=minute+15;a.LastProgressMinute=minute;a.ProgressX=states[v].Residents[p].X;a.ProgressZ=states[v].Residents[p].Z;if(action!=SurvivalAction.Approaching)a.Partner=-1;states[v].Residents[p].Action=action;navigation[v].Cancel(p);
        }
        void Search(int v,int p,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];var g=habitats[v].Navigation;int best=-1,bestSector=-1;double score=double.PositiveInfinity;
            bool dispersing=minute<a.DispersalUntil;
            double awayX=s.X-a.DispersalFromX,awayZ=s.Z-a.DispersalFromZ;
            double awayLen=Math.Sqrt(awayX*awayX+awayZ*awayZ);
            if(awayLen>1e-6){awayX/=awayLen;awayZ/=awayLen;}else dispersing=false;
            // Sample the terrain, never the list of undiscovered resources. Visit memory prevents a fixed route.
            for(int n=0;n<48;n++)
            {
                int cell=(int)(Roll(a)*(g.Count-1));if(!g.ValidCell(cell))continue;double d=Distance(s.X,s.Z,g.X(cell),g.Z(cell));if(d<3||d>rules.Social.SearchLegMetres*2.5)continue;
                int sector=Math.Min(7,(cell%g.Width)*8/g.Width)+8*Math.Min(7,(cell/g.Width)*8/g.Height);
                double cost=a.Visits[sector]*30+Math.Abs(d-rules.Social.SearchLegMetres)+Roll(a)*8;
                if(a.PactPartner>=0&&(sector%2)!=(p<a.PactPartner?0:1))cost+=60;
                if(dispersing)
                {
                    double candX=g.X(cell)-s.X,candZ=g.Z(cell)-s.Z;
                    double candLen=Math.Sqrt(candX*candX+candZ*candZ);
                    if(candLen>1e-6)
                    {
                        double dot=awayX*(candX/candLen)+awayZ*(candZ/candLen);
                        if(dot<0.5)cost+=300*(0.5-dot)+150;
                        if(d<10)cost+=200;
                    }
                }
                if(cost<score){score=cost;best=cell;bestSector=sector;}
            }
            if(best<0)
            {
                for(int n=0;n<48;n++)
                {
                    int cell=(int)(Roll(a)*(g.Count-1));if(!g.ValidCell(cell))continue;double d=Distance(s.X,s.Z,g.X(cell),g.Z(cell));if(d<3||d>rules.Social.SearchLegMetres*2.5)continue;
                    int sector=Math.Min(7,(cell%g.Width)*8/g.Width)+8*Math.Min(7,(cell/g.Width)*8/g.Height);
                    double cost=a.Visits[sector]*30+Math.Abs(d-rules.Social.SearchLegMetres)+Roll(a)*8;
                    if(a.PactPartner>=0&&(sector%2)!=(p<a.PactPartner?0:1))cost+=60;
                    if(cost<score){score=cost;best=cell;bestSector=sector;}
                }
            }
            if(best<0){s.Action=SurvivalAction.Resting;return;}
            a.SearchSector=bestSector;a.Visits[bestSector]=Math.Min(1000000,a.Visits[bestSector]+1);SetSocialDestination(v,p,SurvivalAction.Searching,g.X(best),g.Z(best),minute);
        }
        void ClearPact(int v,int p,int q){var a=social[v].Agents[p];a.PactPartner=-1;a.WaitingForPartner=a.ReturningToPartner=false;var b=social[v].Agents[q];if(b.PactPartner==p){b.PactPartner=-1;b.WaitingForPartner=b.ReturningToPartner=false;}}
        void Meet(int v,int p,int q,double minute)
        {
            var s=states[v].Residents[p];var other=states[v].Residents[q];var a=social[v].Agents[p];var b=social[v].Agents[q];
            if(!other.Alive||other.Action==SurvivalAction.Talking||other.Action==SurvivalAction.Gathering||(Critical(s)||Critical(other))&&!EmergencyPurpose(v,p,q,minute)||!ConversationPurpose(v,p,q,minute)&&!ConversationPurpose(v,q,p,minute)&&!CanGiveEmergencySupplies(v,p,q)&&!CanGiveEmergencySupplies(v,q,p)||!Visible(v,s.X,s.Z,other.X,other.Z,rules.Social.ConversationMetres))
            {
                s.Action=SurvivalAction.Idle;
                a.Partner=-1;
                a.Relations[q].NextContactMinute=minute+30.0;
                b.Relations[p].NextContactMinute=minute+30.0;
                return;
            }
            a.Relations[q].Spoke=b.Relations[p].Spoke=true;a.Relations[q].LastConversationX=s.X;a.Relations[q].LastConversationZ=s.Z;b.Relations[p].LastConversationX=other.X;b.Relations[p].LastConversationZ=other.Z;
            a.TargetResource=b.TargetResource=-1;a.Partner=q;b.Partner=p;a.NextContact=b.NextContact=minute+rules.Social.ContactCooldownMinutes;a.Relations[q].NextContactMinute=b.Relations[p].NextContactMinute=minute+rules.Social.PartnerCooldownMinutes;a.BusyUntil=b.BusyUntil=minute+Math.Min(rules.Social.ConversationSeconds,Critical(s)||Critical(other)?rules.Social.EmergencyConversationSeconds:rules.Social.ConversationSeconds)/60;
            s.Action=other.Action=SurvivalAction.Talking;navigation[v].Cancel(p);navigation[v].Cancel(q);
            double willingness=villageProfiles[v][q].Sociability*.4+villageProfiles[v][q].Cooperation*.3+b.Relations[p].Trust*.3-b.Relations[p].Resentment*.6;
            if(willingness<25)
            {
                double concernP=ReputationConcern(villageProfiles[v][p]);
                bool oliveBranch=false;
                if(concernP>=45)
                {
                    int unshared=UnsharedResource(v,p,q);
                    if(unshared>=0)
                    {
                        var info=a.Knowledge[unshared];var known=b.Knowledge[unshared];
                        double confidence=info.Confidence*(.5+b.Relations[p].Credibility*.005)*.9;
                        bool witnessImmune=known.Evidence==EvidenceKind.Witnessed&&known.Quantity<=0.05&&info.Quantity>0.05;
                        if(!witnessImmune&&(known.Evidence==EvidenceKind.Unknown||info.ObservedMinute>known.ObservedMinute))
                        {
                            a.Relations[q].SharedResources[unshared]=info.Revision;known.Revision++;
                            if(known.Evidence!=EvidenceKind.Witnessed)known.Evidence=EvidenceKind.Hearsay;
                            known.Source=p;known.Origin=info.Origin;known.Hops=info.Hops+1;
                            known.ObservedMinute=Math.Max(known.ObservedMinute,info.ObservedMinute);
                            known.ReceivedMinute=minute;known.Quantity=info.Quantity;
                            known.Confidence=Math.Max(known.Confidence,confidence);
                            known.RetryMinute=info.RetryMinute;
                        }
                        b.Relations[p].Trust=Clamp(b.Relations[p].Trust+12,0,100);
                        b.Relations[p].Resentment=Math.Max(0,b.Relations[p].Resentment-15);
                        a.Relations[q].Affinity=Clamp(a.Relations[q].Affinity+3,-100,100);
                        b.Relations[p].ConsecutiveRefusals=0;a.Relations[q].ConsecutiveRefusals=0;
                        willingness+=25;oliveBranch=true;
                        Log(v,p,q,SocialEventKind.Shared,SocialReason.Compassion,minute,unshared,evidence:info.Evidence,confidence:confidence,origin:info.Origin,hops:info.Hops+1);
                    }
                    else if(s.Water>1&&other.Thirst>60||s.Food>1&&other.Hunger>60)
                    {
                        double amount=0;
                        if(other.Thirst>60&&s.Water>1){amount=Math.Min(.5,villageProfiles[v][q].WaterCarryCapacity-other.Water);other.Water+=amount;s.Water-=amount;}
                        else if(other.Hunger>60&&s.Food>1){amount=Math.Min(.5,villageProfiles[v][q].FoodCarryCapacity-other.Food);other.Food+=amount;s.Food-=amount;}
                        if(amount>0)
                        {
                            b.Relations[p].Trust=Clamp(b.Relations[p].Trust+15,0,100);
                            b.Relations[p].Resentment=Math.Max(0,b.Relations[p].Resentment-20);
                            b.Relations[p].ConsecutiveRefusals=0;a.Relations[q].ConsecutiveRefusals=0;
                            willingness+=30;oliveBranch=true;
                            Log(v,p,q,SocialEventKind.SharedSupplies,SocialReason.Compassion,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                        }
                    }
                }
                if(!oliveBranch&&willingness<25)
                {
                    b.Relations[p].ConsecutiveRefusals++;a.Relations[q].ConsecutiveRefusals++;
                    Log(v,q,p,SocialEventKind.Refused,SocialReason.Distrust,minute);
                    EndConversation(v,p,minute);
                    double backoff=Math.Min(120.0,rules.Social.PartnerCooldownMinutes*Math.Pow(1.5,Math.Min(4,b.Relations[p].ConsecutiveRefusals-1)));
                    double concernQ=ReputationConcern(villageProfiles[v][q]);
                    if(concernP<35||concernQ<35)
                    {
                        backoff=Math.Max(backoff,60.0);
                        if(concernP<35)a.DispersalUntil=minute+10.0;
                        if(concernQ<35)b.DispersalUntil=minute+10.0;
                    }
                    a.NextContact=Math.Max(a.NextContact,minute+1.0);b.NextContact=Math.Max(b.NextContact,minute+1.0);
                    a.Relations[q].NextContactMinute=Math.Max(a.Relations[q].NextContactMinute,minute+backoff);
                    b.Relations[p].NextContactMinute=Math.Max(b.Relations[p].NextContactMinute,minute+backoff);
                    return;
                }
            }
            a.Relations[q].ConsecutiveRefusals=0;b.Relations[p].ConsecutiveRefusals=0;
            Exchange(v,p,q,minute,false,false,out bool pAskedWater,out bool pAskedFood);
            Exchange(v,q,p,minute,pAskedWater,pAskedFood,out _,out _);
            TryTrade(v,p,q,minute);
            Donate(v,p,q,minute);Donate(v,q,p,minute);if(Critical(s)||Critical(other))return;
            if(a.PactPartner<0&&b.PactPartner<0&&minute>=a.Relations[q].NextPactMinute&&minute>=b.Relations[p].NextPactMinute&&NeedsAnySupply(v,p)&&NeedsAnySupply(v,q)&&villageProfiles[v][p].Cooperation+villageProfiles[v][q].Cooperation+a.Relations[q].Trust+b.Relations[p].Trust>200)
            {
                a.Relations[q].NextPactMinute=b.Relations[p].NextPactMinute=minute+rules.Social.PactMinutes*2;a.PactPartner=q;b.PactPartner=p;a.MeetingX=b.MeetingX=s.X;a.MeetingZ=b.MeetingZ=s.Z;a.MeetingMinute=b.MeetingMinute=minute+rules.Social.PactMinutes*.65;a.PactExpires=b.PactExpires=minute+rules.Social.PactMinutes;
                Log(v,p,q,SocialEventKind.Agreed,SocialReason.Promise,minute);
            }
            Gossip(v,p,q,minute);Gossip(v,q,p,minute);
        }
        bool ExchangeTopic(int v,int seeker,int teller,ResourceKind kind,double minute)
        {
            var s=states[v].Residents[seeker];var a=social[v].Agents[seeker];var b=social[v].Agents[teller];var t=villageProfiles[v][teller];
            int resource=KnownResource(v,teller,kind,minute);bool ask=ShouldAsk(v,seeker,teller,kind,minute);
            if(ask)
            {
                if(kind==ResourceKind.Water)a.Relations[teller].NextWaterQuestion=minute+rules.Social.QuestionRetryMinutes;
                else a.Relations[teller].NextFoodQuestion=minute+rules.Social.QuestionRetryMinutes;
                int targetResource=resource;
                if(targetResource<0)
                {
                    var res=habitats[v].Resources;
                    for(int i=0;i<res.Length;i++)if(res[i].Kind==kind){targetResource=i;break;}
                }
                Log(v,seeker,teller,SocialEventKind.Asked,SocialReason.Need,minute,resource:targetResource);
            }
            if(!ask)return false;
            if(resource<0)
            {
                int targetResource=-1;
                var res=habitats[v].Resources;
                for(int i=0;i<res.Length;i++)if(res[i].Kind==kind){targetResource=i;break;}
                Log(v,teller,seeker,SocialEventKind.UnknownResource,SocialReason.Scarcity,minute,resource:targetResource,origin:teller);
                return true;
            }
            var info=b.Knowledge[resource];var rel=b.Relations[seeker];
            if(rel.SharedResources[resource]>=info.Revision)
            {
                double conf=info.Confidence*(.5+a.Relations[teller].Credibility*.005)*.9;
                Log(v,teller,seeker,SocialEventKind.Shared,SocialReason.Compassion,minute,resource,evidence:info.Evidence,confidence:conf,origin:info.Origin,hops:info.Hops+1);
                return true;
            }
            double generosity=t.Generosity*.5+t.Cooperation*.2+rel.Trust*.3-t.Secrecy*.6-rel.Resentment*.4+(s.Thirst>85?15:0)-(info.Quantity<2?20:0);
            if(generosity<15)
            {
                var suspicion=a.Relations[teller];if(suspicion.Suspicion<55)suspicion.AccusationRevision++;suspicion.Suspicion=Math.Max(suspicion.Suspicion,55);suspicion.AccusationEvidence=EvidenceKind.Witnessed;suspicion.AccusationSource=suspicion.AccusationOrigin=seeker;suspicion.AccusationHops=0;suspicion.AccusationMinute=minute;suspicion.Resentment=Clamp(suspicion.Resentment+villageProfiles[v][seeker].Envy*.08,0,100);
                Log(v,teller,seeker,SocialEventKind.Withheld,t.Secrecy>50?SocialReason.Secrecy:SocialReason.Scarcity,minute,evidence:EvidenceKind.Witnessed,confidence:100,subject:teller,origin:seeker);
                return true;
            }
            var known=a.Knowledge[resource];double confidence=info.Confidence*(.5+a.Relations[teller].Credibility*.005)*.9;
            bool witnessImmune=known.Evidence==EvidenceKind.Witnessed&&known.Quantity<=0.05&&info.Quantity>0.05;
            bool update=!witnessImmune&&info.Origin!=seeker&&info.Hops<8&&(known.Evidence==EvidenceKind.Unknown||info.ObservedMinute>known.ObservedMinute||(known.Evidence!=EvidenceKind.Witnessed&&info.Evidence==EvidenceKind.Witnessed)||(known.Evidence!=EvidenceKind.Witnessed&&confidence>known.Confidence));
            if(update)
            {
                rel.SharedResources[resource]=info.Revision;known.Revision++;
                if(known.Evidence!=EvidenceKind.Witnessed)known.Evidence=EvidenceKind.Hearsay;
                known.Source=teller;known.Origin=info.Origin;known.Hops=info.Hops+1;
                known.ObservedMinute=Math.Max(known.ObservedMinute,info.ObservedMinute);
                known.ReceivedMinute=minute;known.Quantity=info.Quantity;
                known.Confidence=Math.Max(known.Confidence,confidence);
                known.RetryMinute=info.RetryMinute;
            }
            else{rel.SharedResources[resource]=info.Revision;return true;}
            a.Relations[teller].Affinity=Clamp(a.Relations[teller].Affinity+2,-100,100);Log(v,teller,seeker,SocialEventKind.Shared,SocialReason.Compassion,minute,resource,evidence:info.Evidence,confidence:confidence,origin:info.Origin,hops:info.Hops+1);
            if(a.Relations[teller].Suspicion>0){a.Relations[teller].Suspicion=Math.Max(0,a.Relations[teller].Suspicion-30);a.Relations[teller].Resentment=Math.Max(0,a.Relations[teller].Resentment-5);Log(v,seeker,teller,SocialEventKind.Corrected,SocialReason.Compassion,minute,subject:teller,evidence:EvidenceKind.Witnessed,confidence:100,origin:seeker);}
            return true;
        }
        void Exchange(int v,int seeker,int teller,double minute,bool excludeWater,bool excludeFood,out bool askedWater,out bool askedFood)
        {
            var s=states[v].Residents[seeker];var a=social[v].Agents[seeker];var b=social[v].Agents[teller];var t=villageProfiles[v][teller];
            askedWater=false;askedFood=false;
            if(!excludeWater&&NeedsSupply(v,seeker,ResourceKind.Water))askedWater=ExchangeTopic(v,seeker,teller,ResourceKind.Water,minute);
            if(!excludeFood&&NeedsSupply(v,seeker,ResourceKind.Food))askedFood=ExchangeTopic(v,seeker,teller,ResourceKind.Food,minute);
            bool asked=askedWater||askedFood;
            if(!asked&&!ShouldAsk(v,seeker,teller,ResourceKind.Water,minute)&&!ShouldAsk(v,seeker,teller,ResourceKind.Food,minute))
            {
                int resource=UnsharedResource(v,teller,seeker);if(resource<0)return;
                var info=b.Knowledge[resource];var rel=b.Relations[seeker];if(rel.SharedResources[resource]>=info.Revision)return;
                double generosity=t.Generosity*.5+t.Cooperation*.2+rel.Trust*.3-t.Secrecy*.6-rel.Resentment*.4+(s.Thirst>85?15:0)-(info.Quantity<2?20:0);
                if(generosity<15)
                {
                    var suspicion=a.Relations[teller];if(suspicion.Suspicion<55)suspicion.AccusationRevision++;suspicion.Suspicion=Math.Max(suspicion.Suspicion,55);suspicion.AccusationEvidence=EvidenceKind.Witnessed;suspicion.AccusationSource=suspicion.AccusationOrigin=seeker;suspicion.AccusationHops=0;suspicion.AccusationMinute=minute;suspicion.Resentment=Clamp(suspicion.Resentment+villageProfiles[v][seeker].Envy*.08,0,100);
                    Log(v,teller,seeker,SocialEventKind.Withheld,t.Secrecy>50?SocialReason.Secrecy:SocialReason.Scarcity,minute,evidence:EvidenceKind.Witnessed,confidence:100,subject:teller,origin:seeker);return;
                }
                var known=a.Knowledge[resource];double confidence=info.Confidence*(.5+a.Relations[teller].Credibility*.005)*.9;
                bool witnessImmune=known.Evidence==EvidenceKind.Witnessed&&known.Quantity<=0.05&&info.Quantity>0.05;
                bool update=!witnessImmune&&info.Origin!=seeker&&info.Hops<8&&(known.Evidence==EvidenceKind.Unknown||info.ObservedMinute>known.ObservedMinute||(known.Evidence!=EvidenceKind.Witnessed&&info.Evidence==EvidenceKind.Witnessed)||(known.Evidence!=EvidenceKind.Witnessed&&confidence>known.Confidence));
                if(update)
                {
                    rel.SharedResources[resource]=info.Revision;known.Revision++;
                    if(known.Evidence!=EvidenceKind.Witnessed)known.Evidence=EvidenceKind.Hearsay;
                    known.Source=teller;known.Origin=info.Origin;known.Hops=info.Hops+1;
                    known.ObservedMinute=Math.Max(known.ObservedMinute,info.ObservedMinute);
                    known.ReceivedMinute=minute;known.Quantity=info.Quantity;
                    known.Confidence=Math.Max(known.Confidence,confidence);
                    known.RetryMinute=info.RetryMinute;
                }
                else{rel.SharedResources[resource]=info.Revision;return;}
                a.Relations[teller].Affinity=Clamp(a.Relations[teller].Affinity+2,-100,100);Log(v,teller,seeker,SocialEventKind.Shared,SocialReason.Compassion,minute,resource,evidence:info.Evidence,confidence:confidence,origin:info.Origin,hops:info.Hops+1);
                if(a.Relations[teller].Suspicion>0){a.Relations[teller].Suspicion=Math.Max(0,a.Relations[teller].Suspicion-30);a.Relations[teller].Resentment=Math.Max(0,a.Relations[teller].Resentment-5);Log(v,seeker,teller,SocialEventKind.Corrected,SocialReason.Compassion,minute,subject:teller,evidence:EvidenceKind.Witnessed,confidence:100,origin:seeker);}
            }
        }
        void Donate(int v,int p,int q,double minute)
        {
            var donor=states[v].Residents[p];var receiver=states[v].Residents[q];var t=villageProfiles[v][p];var relation=social[v].Agents[p].Relations[q];
            if(t.Generosity+relation.Trust-relation.Resentment<100)return;double amount=0;
            if(receiver.Thirst>75&&receiver.Water<.1&&donor.Water>1){amount=Math.Min(.5,villageProfiles[v][q].WaterCarryCapacity-receiver.Water);receiver.Water+=amount;donor.Water-=amount;}
            else if(receiver.Hunger>75&&receiver.Food<.1&&donor.Food>1){amount=Math.Min(.5,villageProfiles[v][q].FoodCarryCapacity-receiver.Food);receiver.Food+=amount;donor.Food-=amount;}
            if(amount>0){social[v].Agents[q].Relations[p].Trust=Clamp(social[v].Agents[q].Relations[p].Trust+8,0,100);Log(v,p,q,SocialEventKind.SharedSupplies,SocialReason.Compassion,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);}
        }
        int FindResourceSiteKind(int v,ResourceKind kind){var res=habitats[v].Resources;for(int i=0;i<res.Length;i++)if(res[i].Kind==kind)return i;return -1;}
        bool TryTrade(int v,int p,int q,double minute)
        {
            var sp=states[v].Residents[p];var sq=states[v].Residents[q];
            var tp=villageProfiles[v][p];var tq=villageProfiles[v][q];
            var ap=social[v].Agents[p];var aq=social[v].Agents[q];
            var relP=ap.Relations[q];var relQ=aq.Relations[p];
            if(relP.Trust<15||relQ.Trust<15||relP.Resentment>=65||relQ.Resentment>=65)return false;

            double villageFood=states[v].Food,villageWater=states[v].Water;
            double priceRatio=Clamp((villageFood+1.0)/(villageWater+1.0),0.25,4.0);

            // Case 1: p has surplus Food (and needs Water), q has surplus Water (and needs Food)
            bool pSurplusFood=sp.Food>=0.8&&(sp.Water<0.8||sp.Thirst>40);
            bool qSurplusWater=sq.Water>=0.8&&(sq.Food<0.8||sq.Hunger>40);
            if(pSurplusFood&&qSurplusWater)
            {
                double water=Math.Min(0.5,Math.Min(sq.Water-0.2,tp.WaterCarryCapacity-sp.Water));
                double food=water*priceRatio;
                if(water>0.1&&food>0.1&&sp.Food>=food&&tq.FoodCarryCapacity-sq.Food>=food)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Food);
                    var offer=new TradeOffer{OfferedKind=ResourceKind.Food,OfferedAmount=food,RequestedKind=ResourceKind.Water,RequestedAmount=water,Mode=CurrencyMode.CommodityBarter,PriceRatio=priceRatio};
                    sp.Food-=offer.OfferedAmount;sq.Food+=offer.OfferedAmount;
                    sq.Water-=offer.RequestedAmount;sp.Water+=offer.RequestedAmount;
                    relP.Trust=Clamp(relP.Trust+6,0,100);relQ.Trust=Clamp(relQ.Trust+6,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-8);relQ.Resentment=Math.Max(0,relQ.Resentment-8);
                    Log(v,p,q,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    return true;
                }
            }

            // Case 2: p has surplus Water (and needs Food), q has surplus Food (and needs Water)
            bool pSurplusWater=sp.Water>=0.8&&(sp.Food<0.8||sp.Hunger>40);
            bool qSurplusFood=sq.Food>=0.8&&(sq.Water<0.8||sq.Thirst>40);
            if(pSurplusWater&&qSurplusFood)
            {
                double food=Math.Min(0.5,Math.Min(sq.Food-0.2,tp.FoodCarryCapacity-sp.Food));
                double water=food/priceRatio;
                if(food>0.1&&water>0.1&&sp.Water>=water&&tq.WaterCarryCapacity-sq.Water>=water)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Water);
                    var offer=new TradeOffer{OfferedKind=ResourceKind.Water,OfferedAmount=water,RequestedKind=ResourceKind.Food,RequestedAmount=food,Mode=CurrencyMode.CommodityBarter,PriceRatio=1.0/priceRatio};
                    sp.Water-=offer.OfferedAmount;sq.Water+=offer.OfferedAmount;
                    sq.Food-=offer.RequestedAmount;sp.Food+=offer.RequestedAmount;
                    relP.Trust=Clamp(relP.Trust+6,0,100);relQ.Trust=Clamp(relQ.Trust+6,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-8);relQ.Resentment=Math.Max(0,relQ.Resentment-8);
                    Log(v,p,q,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    return true;
                }
            }

            // Case 3: Metallic Coin Trading
            double waterCoinPrice=Clamp(2.0*((habitats[v].WaterCapacity+1.0)/(villageWater+1.0)),0.5,5.0);
            double foodCoinPrice=Clamp(2.0*((habitats[v].FoodCapacity+1.0)/(villageFood+1.0)),0.5,5.0);

            if(sp.Coins>=0.5&&(sp.Water<0.8||sp.Thirst>40)&&sq.Water>=1.0)
            {
                double water=Math.Min(0.5,Math.Min(sq.Water-0.2,tp.WaterCarryCapacity-sp.Water));
                double cost=water*waterCoinPrice;
                if(water>0.1&&sp.Coins>=cost)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Water);
                    sp.Coins-=cost;sq.Coins+=cost;
                    sq.Water-=water;sp.Water+=water;
                    relP.Trust=Clamp(relP.Trust+8,0,100);relQ.Trust=Clamp(relQ.Trust+8,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-10);relQ.Resentment=Math.Max(0,relQ.Resentment-10);
                    Log(v,p,q,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    return true;
                }
            }

            if(sp.Coins>=0.5&&(sp.Food<0.8||sp.Hunger>40)&&sq.Food>=1.0)
            {
                double food=Math.Min(0.5,Math.Min(sq.Food-0.2,tp.FoodCarryCapacity-sp.Food));
                double cost=food*foodCoinPrice;
                if(food>0.1&&sp.Coins>=cost)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Food);
                    sp.Coins-=cost;sq.Coins+=cost;
                    sq.Food-=food;sp.Food+=food;
                    relP.Trust=Clamp(relP.Trust+8,0,100);relQ.Trust=Clamp(relQ.Trust+8,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-10);relQ.Resentment=Math.Max(0,relQ.Resentment-10);
                    Log(v,p,q,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    return true;
                }
            }

            if(sq.Coins>=0.5&&(sq.Water<0.8||sq.Thirst>40)&&sp.Water>=1.0)
            {
                double water=Math.Min(0.5,Math.Min(sp.Water-0.2,tq.WaterCarryCapacity-sq.Water));
                double cost=water*waterCoinPrice;
                if(water>0.1&&sq.Coins>=cost)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Water);
                    sq.Coins-=cost;sp.Coins+=cost;
                    sp.Water-=water;sq.Water+=water;
                    relP.Trust=Clamp(relP.Trust+8,0,100);relQ.Trust=Clamp(relQ.Trust+8,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-10);relQ.Resentment=Math.Max(0,relQ.Resentment-10);
                    Log(v,q,p,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:q);
                    return true;
                }
            }

            if(sq.Coins>=0.5&&(sq.Food<0.8||sq.Hunger>40)&&sp.Food>=1.0)
            {
                double food=Math.Min(0.5,Math.Min(sp.Food-0.2,tq.FoodCarryCapacity-sq.Food));
                double cost=food*foodCoinPrice;
                if(food>0.1&&sq.Coins>=cost)
                {
                    int resSite=FindResourceSiteKind(v,ResourceKind.Food);
                    sq.Coins-=cost;sp.Coins+=cost;
                    sp.Food-=food;sq.Food+=food;
                    relP.Trust=Clamp(relP.Trust+8,0,100);relQ.Trust=Clamp(relQ.Trust+8,0,100);
                    relP.Resentment=Math.Max(0,relP.Resentment-10);relQ.Resentment=Math.Max(0,relQ.Resentment-10);
                    Log(v,q,p,SocialEventKind.Traded,SocialReason.Barter,minute,resource:resSite,evidence:EvidenceKind.Witnessed,confidence:100,origin:q);
                    return true;
                }
            }
            return false;
        }
        void Gossip(int v,int p,int q,double minute)
        {
            var a=social[v].Agents[p];var b=social[v].Agents[q];var t=villageProfiles[v][p];if(Roll(a)*100>t.Gossip)return;
            var sp=states[v].Residents[p];var sq=states[v].Residents[q];if(sp.Thirst>50||sp.Hunger>50||sq.Thirst>50||sq.Hunger>50)return;
            int subject = -1;
            double strongest = 40;
            for (int n = 0; n < states[v].Residents.Length; n++)
            {
                if (n == p || n == q) continue;
                var claimN = a.Relations[n];
                if (claimN.Suspicion <= strongest) continue;
                if (claimN.AccusationOrigin == q || claimN.AccusationHops >= 8) continue;
                if (b.Relations[n].Suspicion >= claimN.Suspicion - 15) continue;
                if (a.Relations[q].SharedRumours != null && a.Relations[q].SharedRumours[n] >= claimN.AccusationRevision) continue;

                strongest = claimN.Suspicion;
                subject = n;
            }
            if (subject < 0) return;
            var claim = a.Relations[subject];
            var target = b.Relations[subject];
            if (a.Relations[q].SharedRumours == null) { a.Relations[q].SharedRumours = new int[states[v].Residents.Length]; Array.Fill(a.Relations[q].SharedRumours, -1); }
            a.Relations[q].SharedRumours[subject] = claim.AccusationRevision;
            double confidence=claim.Suspicion*(.4+b.Relations[p].Credibility*.005)*.8*Math.Exp(-Math.Max(0,minute-claim.AccusationMinute)/(rules.Social.MemoryHours*60));
            // Repetition never upgrades a belief or overwhelms stronger direct knowledge.
            if(confidence>target.Suspicion&&target.AccusationEvidence!=EvidenceKind.Witnessed){target.AccusationRevision++;target.Suspicion=confidence;target.AccusationSource=p;target.AccusationOrigin=claim.AccusationOrigin;target.AccusationHops=claim.AccusationHops+1;target.AccusationMinute=claim.AccusationMinute;target.AccusationEvidence=EvidenceKind.Hearsay;target.Resentment=Clamp(target.Resentment+confidence*villageProfiles[v][q].Envy*.001,0,100);target.Trust=Clamp(target.Trust-confidence*.04,0,100);}
            else return;
            Log(v,p,q,SocialEventKind.Rumour,t.Envy>50?SocialReason.Envy:SocialReason.Testimony,minute,subject:subject,evidence:claim.AccusationEvidence,confidence:confidence,origin:claim.AccusationOrigin,hops:claim.AccusationHops+1);
            if(a.BetrayalReadiness>70.0&&a.ContractEmployer>=0&&a.ContractEmployer<states[v].Residents.Length)
            {
                int emp=a.ContractEmployer;
                var empAgent=social[v].Agents[emp];
                int secretSite=empAgent.OwnedResource>=0?empAgent.OwnedResource:empAgent.ClaimedResource;
                if(secretSite>=0&&secretSite<habitats[v].Resources.Length&&social[v].Stock[secretSite]>0.05)
                {
                    var targetK=b.Knowledge[secretSite];
                    if(targetK.Evidence==EvidenceKind.Unknown||targetK.Quantity<=0.05)
                    {
                        targetK.Evidence=EvidenceKind.Hearsay;
                        targetK.Source=p;
                        targetK.Origin=p;
                        targetK.Hops=1;
                        targetK.Quantity=social[v].Stock[secretSite];
                        targetK.ObservedMinute=minute;
                        targetK.ReceivedMinute=minute;
                        targetK.Confidence=90.0;
                        targetK.Revision++;
                        Log(v,p,q,SocialEventKind.SecretLeaked,SocialReason.Rebellion,minute,secretSite,evidence:EvidenceKind.Witnessed,confidence:90,origin:p);
                    }
                }
            }
        }
        void SocialArrival(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(s.Action==SurvivalAction.Migrating)
            {
                int targetV = a.MigrationTargetVillage;
                if (targetV >= 0 && targetV < states.Length && targetV != v)
                {
                    bool ok = InitiateTransit(v, p, targetV, TravelerKind.Migrant);
                    if (ok)
                    {
                        Log(v,p,-1,SocialEventKind.MigrationDeparted,SocialReason.Migration,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    }
                    else
                    {
                        s.Action = SurvivalAction.Idle;
                        navigation[v].Cancel(p);
                    }
                }
                else
                {
                    s.Action = SurvivalAction.Idle;
                    navigation[v].Cancel(p);
                }
                return;
            }
            if(s.Action==SurvivalAction.ToShelter){s.Action=SurvivalAction.Sleeping;return;}
            if(s.Action==SurvivalAction.ToMarket){s.Action=SurvivalAction.Trading;return;}
            if(s.Action==SurvivalAction.Patrolling)
            {
                a.PatrolLeg=1-a.PatrolLeg;
                double nextX=a.PatrolLeg==0?a.PatrolFromX:a.PatrolToX;
                double nextZ=a.PatrolLeg==0?a.PatrolFromZ:a.PatrolToZ;
                SetSocialDestination(v,p,SurvivalAction.Patrolling,nextX,nextZ,minute);
                return;
            }
            if(a.TargetResource>=0){s.Action=SurvivalAction.Gathering;a.BusyUntil=minute+rules.Social.GatherSeconds/60;}
            else s.Action=SurvivalAction.Idle;
        }

        void TransferMigrant(int sourceV,int targetV,int p,double minute)
        {
            var sA=states[sourceV].Residents[p];var aA=social[sourceV].Agents[p];
            int targetP = -1;
            if(!homogeneousCohort)
            {
                for(int q=0;q<states[targetV].Residents.Length;q++)
                {
                    if(states[targetV].Residents[q].ProfileId==sA.ProfileId)
                    {
                        targetP = q;
                        break;
                    }
                }
                if(targetP<0)
                {
                    for(int q=0;q<states[targetV].Residents.Length;q++)
                    {
                        if(states[targetV].Residents[q].Departed || !states[targetV].Residents[q].Alive)
                        {
                            targetP = q;
                            break;
                        }
                    }
                }
            }
            else
            {
                for(int q=0;q<states[targetV].Residents.Length;q++)
                {
                    if(states[targetV].Residents[q].Departed || !states[targetV].Residents[q].Alive)
                    {
                        targetP = q;
                        break;
                    }
                }
                if(targetP<0 && (!states[targetV].Residents[p].Alive || states[targetV].Residents[p].Departed))
                {
                    targetP = p;
                }
            }
            if(targetP<0)
            {
                var prof = FindProfile(sA.ProfileId) ?? villageProfiles[sourceV][p];
                targetP = ExpandVillageSlot(targetV, prof);
            }

            if(!homogeneousCohort)
            {
                states[targetV].Residents[targetP].ProfileId = sA.ProfileId;
                villageProfiles[targetV][targetP] = villageProfiles[sourceV][p];
            }

            var sB=states[targetV].Residents[targetP];var aB=social[targetV].Agents[targetP];

            // Scrub any previous equity in target slot
            states[targetV].MarketOwnership?.RemoveCoOwner(targetP);
            states[targetV].SiloOwnership?.RemoveCoOwner(targetP);
            states[targetV].WaterFilterOwnership?.RemoveCoOwner(targetP);
            states[targetV].BottlingOwnership?.RemoveCoOwner(targetP);
            states[targetV].BakeryKitchenOwnership?.RemoveCoOwner(targetP);
            states[targetV].ButcherStationOwnership?.RemoveCoOwner(targetP);
            if (social != null && targetV < social.Length && social[targetV] != null)
            {
                social[targetV].WaterFilterOwnership?.RemoveCoOwner(targetP);
                social[targetV].BottlingOwnership?.RemoveCoOwner(targetP);
                social[targetV].BakeryKitchenOwnership?.RemoveCoOwner(targetP);
                social[targetV].ButcherStationOwnership?.RemoveCoOwner(targetP);
            }

            // Transfer vital assets and scrub inherited resident state completely
            sB.Buried = false;
            sB.BodyTemperature = 37.0;
            sB.IsUnconscious = false;
            sB.IsPossessed = false;
            sB.Posture = TacticalPosture.Stand;
            sB.AlertState = GuardAlertState.Green;
            sB.StarvingHours = 0;
            sB.DehydratedHours = 0;
            sB.LaborHours = 0;
            sB.ColdDamage = 0;
            sB.HeatDamage = 0;
            sB.HungerDamage = 0;
            sB.ThirstDamage = 0;
            sB.FatigueDamage = 0;
            sB.HomeStoredFood = 0;
            sB.HomeStoredWater = 0;
            sB.Food = sA.Food;
            sB.Water = sA.Water;
            sB.Coins = sA.Coins;
            sB.CurrentShelter = sA.CurrentShelter;
            sB.Health = sA.Health;
            sB.Hunger = sA.Hunger;
            sB.Thirst = sA.Thirst;
            sB.Fatigue = sA.Fatigue;
            sB.Morale = Math.Min(100.0, sA.Morale + 15.0);
            sB.DeathMinute = -1;
            sB.DeathCause = MortalityCause.None;
            sB.Departed = false;
            sB.Action = SurvivalAction.Idle;
            sB.LastMinute = minute;
            sB.ProfileId = sA.ProfileId;
            sB.Skills = sA.Skills;
            sB.QuestItem = sA.QuestItem;
            sB.QuestInventory = (string[])sA.QuestInventory?.Clone();
            sB.QuestInventoryCount = sA.QuestInventoryCount;
            sA.QuestItem = null;
            sA.QuestInventory = null;
            sA.QuestInventoryCount = 0;

            if (Squad != null && Squad.Members != null)
            {
                for (int sm = 0; sm < Squad.Members.Length; sm++)
                {
                    if (Squad.Members[sm].Active && Squad.Members[sm].VillageIndex == sourceV && Squad.Members[sm].ResidentIndex == p)
                    {
                        Squad.Members[sm].VillageIndex = targetV;
                        Squad.Members[sm].ResidentIndex = targetP;
                        break;
                    }
                }
            }

            // Compute arrival entrance portal in target village (reciprocal direction from source village)
            var geoSource=world.Villages[villageIndices[sourceV]].Definition.Geography;
            var geoTarget=world.Villages[villageIndices[targetV]].Definition.Geography;
            double dirX=geoSource.MapXKm-geoTarget.MapXKm;
            double dirZ=geoSource.MapYKm-geoTarget.MapYKm;
            double len=Math.Sqrt(dirX*dirX+dirZ*dirZ);
            if(len<1e-6){dirX=1.0;dirZ=0.0;}else{dirX/=len;dirZ/=len;}

            var gridB=habitats[targetV].Navigation;
            double cx=gridB.OriginX+gridB.Width*gridB.CellSize*0.5;
            double cz=gridB.OriginZ+gridB.Height*gridB.CellSize*0.5;
            double r=Math.Min(gridB.Width,gridB.Height)*gridB.CellSize*0.42;
            double entX=cx+dirX*r;
            double entZ=cz+dirZ*r;
            int cell=gridB.Cell(entX,entZ);
            if(cell<0||!gridB.ValidCell(cell))
            {
                for(int dx=-2;dx<=2;dx++)
                {
                    for(int dz=-2;dz<=2;dz++)
                    {
                        int c=gridB.Cell(entX+dx*gridB.CellSize,entZ+dz*gridB.CellSize);
                        if(gridB.ValidCell(c)){cell=c;break;}
                    }
                    if(gridB.ValidCell(cell))break;
                }
            }
            if(!gridB.ValidCell(cell))cell=gridB.Cell(cx,cz);
            sB.X=gridB.X(cell);
            sB.Z=gridB.Z(cell);
            sB.Y=gridB.Elevations[cell];

            // Reset and scrub agent in target village
            aB.ResetForMigrant(minute);
            aB.RandomState = aA.RandomState != 0 ? aA.RandomState : (uint)((Math.Abs((int)minute) * 1000 + targetP + 1) | 1);
            navigation[targetV].Cancel(targetP);

            // Purge relationships towards targetP from other residents in target village
            for (int q = 0; q < social[targetV].Agents.Length; q++)
            {
                if (q == targetP) continue;
                var otherAgent = social[targetV].Agents[q];
                if (otherAgent != null && otherAgent.Relations != null && targetP < otherAgent.Relations.Length)
                {
                    var rel = otherAgent.Relations[targetP];
                    if (rel != null)
                    {
                        rel.Trust = 50.0;
                        rel.Affinity = 0.0;
                        rel.Resentment = 0.0;
                        rel.Credibility = 50.0;
                        rel.Suspicion = 0.0;
                        rel.Seen = false;
                        rel.CorpseSeen = false;
                        rel.AccusationSource = -1;
                        rel.AccusationOrigin = -1;
                        rel.AccusationHops = 0;
                        rel.AccusationMinute = 0;
                        rel.AccusationEvidence = EvidenceKind.Unknown;
                        rel.Spoke = false;
                        rel.ConsecutiveRefusals = 0;
                        if (rel.SharedResources != null)
                        {
                            for (int k = 0; k < rel.SharedResources.Length; k++) rel.SharedResources[k] = -1;
                        }
                        if (rel.SharedRumours != null)
                        {
                            for (int k = 0; k < rel.SharedRumours.Length; k++) rel.SharedRumours[k] = -1;
                        }
                    }
                    if (otherAgent.Partner == targetP) otherAgent.Partner = -1;
                    if (otherAgent.PactPartner == targetP) otherAgent.PactPartner = -1;
                    if (otherAgent.ContractEmployer == targetP)
                    {
                        otherAgent.ContractEmployer = -1;
                        otherAgent.ContractKind = LaborContractKind.None;
                    }
                    if (otherAgent.EmployerAgent == targetP) otherAgent.EmployerAgent = -1;
                    if (otherAgent.Employees != null)
                    {
                        for (int k = 0; k < otherAgent.EmployeeCount; k++)
                        {
                            if (otherAgent.Employees[k] == targetP)
                            {
                                otherAgent.Employees[k] = -1;
                            }
                        }
                    }
                }
            }

            // Mark departed and vacate resources from source village
            if (sA.CurrentShelter == ShelterKind.House) states[sourceV].VacantHouses++;
            else if (sA.CurrentShelter == ShelterKind.Camp) states[sourceV].VacantCamps++;
            sA.CurrentShelter = ShelterKind.RoughGround;

            states[sourceV].MarketOwnership?.RemoveCoOwner(p);
            states[sourceV].SiloOwnership?.RemoveCoOwner(p);
            states[sourceV].WaterFilterOwnership?.RemoveCoOwner(p);
            states[sourceV].BottlingOwnership?.RemoveCoOwner(p);
            states[sourceV].BakeryKitchenOwnership?.RemoveCoOwner(p);
            states[sourceV].ButcherStationOwnership?.RemoveCoOwner(p);
            if (social != null && sourceV < social.Length && social[sourceV] != null)
            {
                social[sourceV].WaterFilterOwnership?.RemoveCoOwner(p);
                social[sourceV].BottlingOwnership?.RemoveCoOwner(p);
                social[sourceV].BakeryKitchenOwnership?.RemoveCoOwner(p);
                social[sourceV].ButcherStationOwnership?.RemoveCoOwner(p);
            }

            if (aA.FactionId > 0)
            {
                aA.FactionId = 0;
                aA.IsFactionLeader = false;
                aA.FactionLoyalty = 0;
                aA.FactionRank = 0;
            }

            sA.Departed=true;
            sA.Action=SurvivalAction.Idle;
            sA.X=-99999.0;sA.Z=-99999.0;
            aA.Migrating=false;
            aA.RoadTransitProgress=1.0;
            navigation[sourceV].Cancel(p);

            Log(targetV,targetP,-1,SocialEventKind.Discovered,SocialReason.Relief,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:targetP);
        }
        bool WithinResourceReach(int v,int p)
        {
            var a=social[v].Agents[p];if(a.TargetResource<0||(states[v].Residents[p].Action!=SurvivalAction.ToWater&&states[v].Residents[p].Action!=SurvivalAction.ToFood))return false;var site=habitats[v].Resources[a.TargetResource];var s=states[v].Residents[p];
            return Visible(v,s.X,s.Z,site.X,site.Z,1.6);
        }
        void SocialBlocked(int v,int p,double minute)
        {
            var a=social[v].Agents[p];if(a.TargetResource>=0)a.Knowledge[a.TargetResource].UnreachableUntil=minute+rules.Social.BlockedResourceRetryMinutes;a.TargetResource=-1;a.Partner=-1;states[v].Residents[p].Action=SurvivalAction.Idle;
        }
        void ValidateSocial(SocialHabitatState[] saved,double time)
        {
            if(!DiscoveryEnabled){if(saved!=null)throw new ArgumentException("Unexpected social snapshot.");return;}
            if(saved==null||saved.Length!=social.Length)throw new ArgumentException("Missing social snapshot.");var ids=new System.Collections.Generic.HashSet<string>();
            foreach(var h in saved)
            {
                int v=Array.FindIndex(habitats,x=>x.VillageId==h?.VillageId);
                if(v<0||!ids.Add(h.VillageId))throw new ArgumentException("Invalid social village snapshot.");
                int cohort=habitats[v].Placements.Length;
                if(h.Stock==null||h.Stock.Length!=habitats[v].Resources.Length||h.Agents==null||h.Agents.Length!=cohort||h.Journal==null||h.Journal.Length!=rules.Social.JournalCapacity||h.JournalCursor<0||h.JournalCursor>=h.Journal.Length||h.JournalCount<0||h.JournalCount>h.Journal.Length||h.EventSequence<h.JournalCount)throw new ArgumentException("Invalid social village snapshot.");
                for(int r=0;r<h.Stock.Length;r++)if(!SurvivorTraits.Range(h.Stock[r],0,habitats[v].Resources[r].Capacity))throw new ArgumentException("Invalid resource stock.");
                if(h.Factions!=null)
                {
                    if(h.Factions.Length!=8||h.FactionCount<0||h.FactionCount>8)throw new ArgumentException("Invalid factions snapshot.");
                    for(int fi=0;fi<h.Factions.Length;fi++)
                    {
                        var f=h.Factions[fi];
                        if(f.Id<=0)continue;
                        if(f.Id<0||f.Leader<-1||f.Leader>=cohort||f.ColorIndex<0||f.ColorIndex>7||!SurvivorTraits.Range(f.Radius,0,500)||!SurvivorTraits.Range(f.Influence,0,100)||!SurvivorTraits.Range(f.CenterX,-100000,100000)||!SurvivorTraits.Range(f.CenterZ,-100000,100000)||f.MemberCount<0||f.MemberCount>cohort||f.TerritoryResource<-1||f.TerritoryResource>=h.Stock.Length||!SurvivorTraits.Range(f.FormedMinute,0,time)||!SurvivorTraits.Range(f.CouncilX,-100000,100000)||!SurvivorTraits.Range(f.CouncilZ,-100000,100000)||!SurvivorTraits.Range(f.MarketX,-100000,100000)||!SurvivorTraits.Range(f.MarketZ,-100000,100000)||!SurvivorTraits.Range(f.WarehouseX,-100000,100000)||!SurvivorTraits.Range(f.WarehouseZ,-100000,100000)||!SurvivorTraits.Range(f.WarehouseFood,0,100000)||!SurvivorTraits.Range(f.WarehouseWater,0,100000)||!SurvivorTraits.Range(f.WarehouseCoins,0,100000)||!SurvivorTraits.Range(f.TributeDemanded,0,10000)||f.WarehouseGuard<-1||f.WarehouseGuard>=cohort)throw new ArgumentException("Invalid faction entry.");
                    }
                }
                if(h.Territories!=null)
                {
                    if(h.TerritoryCount<0||h.TerritoryCount>SocialHabitatState.MaxTerritoryNodes||h.Territories.Length!=SocialHabitatState.MaxTerritoryNodes)throw new ArgumentException("Invalid territories snapshot.");
                    for(int ti=0;ti<h.TerritoryCount;ti++)
                    {
                        var t=h.Territories[ti];
                        if(!t.Active)continue;
                        if(!Enum.IsDefined(typeof(SovereigntyKind),t.Sovereignty)||!SurvivorTraits.Range(t.Radius,0,500)||!SurvivorTraits.Range(t.CenterX,-100000,100000)||!SurvivorTraits.Range(t.CenterZ,-100000,100000)||!SurvivorTraits.Range(t.TributeRate,0,1.0)||!SurvivorTraits.Range(t.Cohesion,0,100))throw new ArgumentException("Invalid territory entry.");
                    }
                }
                if(h.Territories!=null)
                {
                    if(h.Territories.Length!=SocialHabitatState.MaxTerritoryNodes||h.TerritoryCount<0||h.TerritoryCount>SocialHabitatState.MaxTerritoryNodes)throw new ArgumentException("Invalid territories snapshot.");
                    for(int ti=0;ti<h.TerritoryCount;ti++)
                    {
                        var t=h.Territories[ti];
                        if(t.Active)
                        {
                            if(t.Id<=0||!SurvivorTraits.Range(t.Radius,0,500)||!SurvivorTraits.Range(t.CenterX,-100000,100000)||!SurvivorTraits.Range(t.CenterZ,-100000,100000)||!SurvivorTraits.Range(t.Cohesion,0,100)||!SurvivorTraits.Range(t.TributeRate,0,0.40))throw new ArgumentException("Invalid territory entry.");
                        }
                    }
                }
                for(int p=0;p<h.Agents.Length;p++)
                {
                    var a=h.Agents[p];if(a==null||a.Knowledge==null||a.Knowledge.Length!=h.Stock.Length||a.Relations==null||a.Relations.Length!=cohort||a.Visits==null||a.Visits.Length!=64||a.RandomState==0||a.TargetResource< -1||a.TargetResource>=h.Stock.Length||a.Partner< -1||a.Partner>=cohort||a.Partner==p||a.PactPartner< -1||a.PactPartner>=cohort||a.PactPartner==p||a.ClaimedResource< -1||a.ClaimedResource>=h.Stock.Length||a.AnchoredWaterResource< -1||a.AnchoredWaterResource>=h.Stock.Length||a.AnchoredFoodResource< -1||a.AnchoredFoodResource>=h.Stock.Length||!Enum.IsDefined(typeof(LaborContractKind),a.ContractKind)||a.ContractEmployer< -1||a.ContractEmployer>=cohort||a.OwnedResource< -1||a.OwnedResource>=h.Stock.Length||a.EmployerAgent< -1||a.EmployerAgent>=cohort||a.Employees==null||a.Employees.Length!=4||a.EmployeeCount<0||a.EmployeeCount>4||(a.PatrolLeg!=0&&a.PatrolLeg!=1)||!SurvivorTraits.Range(a.Desperation,0,100)||!SurvivorTraits.Range(a.BetrayalReadiness,0,100)||!SurvivorTraits.Range(a.RoadTransitProgress,0,100)||!SurvivorTraits.Range(a.WarehouseResentment,0,1e9)||a.MigrationTargetVillage<-1||a.MigrationTargetVillage>=habitats.Length||a.FactionId<0||!SurvivorTraits.Range(a.FactionLoyalty,0,100)||a.FactionRank<0||a.FactionRank>3||a.ResidingTerritoryFactionId<0||!SurvivorTraits.Range(a.LastTributePaidMinute,0,time+10081))throw new ArgumentException("Invalid social agent.");
                    foreach(int emp in a.Employees)if(emp< -1||emp>=cohort)throw new ArgumentException("Invalid employee roster.");
                    foreach(double d in new[]{a.PatrolFromX,a.PatrolFromZ,a.PatrolToX,a.PatrolToZ})if(!SurvivorTraits.Range(d,-100000,100000))throw new ArgumentException("Invalid patrol coordinates.");
                    foreach(int visited in a.Visits)if(visited<0||visited>1000000)throw new ArgumentException("Invalid search memory.");
                    foreach(double d in new[]{a.NextPerception,a.NextContact,a.BusyUntil,a.GoalDeadline,a.MeetingMinute,a.PactExpires,a.LastProgressMinute,a.DispersalUntil,a.ContractExpires})if(!SurvivorTraits.Range(d,0,time+10081))throw new ArgumentException("Invalid social deadline.");
                    foreach(double d in new[]{a.DestinationX,a.DestinationZ,a.MeetingX,a.MeetingZ,a.ProgressX,a.ProgressZ,a.DispersalFromX,a.DispersalFromZ})if(!SurvivorTraits.Range(d,-100000,100000))throw new ArgumentException("Invalid social destination.");
                    foreach(var k in a.Knowledge)if(k==null||!Enum.IsDefined(typeof(EvidenceKind),k.Evidence)||!SurvivorTraits.Range(k.Confidence,0,100)||!SurvivorTraits.Range(k.Quantity,0,100000)||!SurvivorTraits.Range(k.ObservedMinute,0,time)||!SurvivorTraits.Range(k.ReceivedMinute,0,time)||!SurvivorTraits.Range(k.RetryMinute,0,time+10081)||k.Source< -1||k.Source>=cohort||k.Origin< -1||k.Origin>=cohort||k.Hops<0||k.Hops>8||k.Revision<0||!SurvivorTraits.Range(k.UnreachableUntil,0,time+1441))throw new ArgumentException("Invalid resource knowledge.");
                    foreach(var r in a.Relations){if(r==null||r.SharedResources==null||r.SharedResources.Length!=h.Stock.Length||(r.SharedRumours!=null&&r.SharedRumours.Length!=cohort))throw new ArgumentException("Missing conversation memory.");foreach(int revision in r.SharedResources)if(revision< -1)throw new ArgumentException("Invalid conversation revision.");if(r.SharedRumours!=null)foreach(int revision in r.SharedRumours)if(revision< -1)throw new ArgumentException("Invalid rumour revision.");if(!SurvivorTraits.Range(r.NextWaterQuestion,0,time+1441)||!SurvivorTraits.Range(r.NextFoodQuestion,0,time+1441)||!SurvivorTraits.Range(r.NextPactMinute,0,time+2881)||!SurvivorTraits.Range(r.NextContactMinute,0,time+1441)||!SurvivorTraits.Range(r.LastConversationX,-100000,100000)||!SurvivorTraits.Range(r.LastConversationZ,-100000,100000)||r.AccusationRevision<0||r.ConsecutiveRefusals<0)throw new ArgumentException("Invalid conversation memory.");if(r==null||!SurvivorTraits.Range(r.Trust,0,100)||!SurvivorTraits.Range(r.Affinity,-100,100)||!SurvivorTraits.Range(r.Resentment,0,100)||!SurvivorTraits.Range(r.Suspicion,0,100)||!SurvivorTraits.Range(r.Credibility,0,100)||!SurvivorTraits.Range(r.LastSeenMinute,0,time)||!SurvivorTraits.Range(r.LastX,-100000,100000)||!SurvivorTraits.Range(r.LastZ,-100000,100000)||r.AccusationSource< -1||r.AccusationSource>=cohort||r.AccusationOrigin< -1||r.AccusationOrigin>=cohort||r.AccusationHops<0||r.AccusationHops>8||!SurvivorTraits.Range(r.AccusationMinute,0,time)||!Enum.IsDefined(typeof(EvidenceKind),r.AccusationEvidence))throw new ArgumentException("Invalid relationship.");}
                }
                foreach(var e in h.Journal)if(e.Sequence!=0&&(e.Sequence<0||e.Sequence>h.EventSequence||!SurvivorTraits.Range(e.Minute,0,time)||e.Actor<0||e.Actor>=cohort||e.Listener< -1||e.Listener>=cohort||e.Subject< -1||e.Subject>=cohort||e.Resource< -1||e.Resource>=h.Stock.Length||!SurvivorTraits.Range(e.Confidence,0,100)||!SurvivorTraits.Range(e.ObservationMinute,0,time)||!SurvivorTraits.Range(e.ResourceQuantity,0,100000)||e.Origin< -1||e.Origin>=cohort||e.Hops<0||e.Hops>8||!Enum.IsDefined(typeof(SocialEventKind),e.Kind)||!Enum.IsDefined(typeof(EvidenceKind),e.Evidence)||!Enum.IsDefined(typeof(SocialReason),e.Reason)))throw new ArgumentException("Invalid journal event.");
            }
        }

        internal void ExpandSocialAgent(int v, int newLen)
        {
            if (social == null || v < 0 || v >= social.Length || social[v] == null) return;
            var h = social[v];
            int oldLen = h.Agents.Length;
            if (newLen <= oldLen) return;

            int siteCount = habitats[v].Resources?.Length ?? 0;
            Array.Resize(ref h.Agents, newLen);

            for (int p = 0; p < oldLen; p++)
            {
                if (h.Agents[p] != null && h.Agents[p].Relations != null)
                {
                    int oldRelLen = h.Agents[p].Relations.Length;
                    Array.Resize(ref h.Agents[p].Relations, newLen);
                    for (int q = oldRelLen; q < newLen; q++)
                    {
                        var rel = new SocialRelation { SharedResources = new int[siteCount], SharedRumours = null };
                        Array.Fill(rel.SharedResources, -1);
                        h.Agents[p].Relations[q] = rel;
                    }
                }
            }

            for (int p = oldLen; p < newLen; p++)
            {
                var a = new SocialAgentState
                {
                    Knowledge = new ResourceKnowledge[siteCount],
                    Relations = new SocialRelation[newLen],
                    RandomState = (uint)(p + 1) * 2654435761u,
                    OwnedResource = -1,
                    EmployerAgent = -1,
                    Employees = new int[4] { -1, -1, -1, -1 },
                    EmployeeCount = 0,
                    PatrolLeg = 0,
                    FactionId = 0,
                    IsFactionLeader = false,
                    FactionLoyalty = 50.0
                };
                h.Agents[p] = a;
                for (int r = 0; r < siteCount; r++) a.Knowledge[r] = new ResourceKnowledge();
                for (int q = 0; q < newLen; q++)
                {
                    var rel = new SocialRelation { SharedResources = new int[siteCount], SharedRumours = null };
                    Array.Fill(rel.SharedResources, -1);
                    a.Relations[q] = rel;
                }
                if (h.TerritoryCount < SocialHabitatState.MaxTerritoryNodes)
                {
                    var plc = habitats[v].Placements[p];
                    double hx = plc.ShelterX != 0 ? plc.ShelterX : plc.HomeX;
                    double hz = plc.ShelterZ != 0 ? plc.ShelterZ : plc.HomeZ;
                    var nav = habitats[v].Navigation;
                    int c1 = -1, c2 = -1;
                    if (nav != null)
                    {
                        if (nav.CellOwnerResident == null || nav.CellOwnerResident.Length != nav.Count)
                            nav.CellOwnerResident = new ushort[nav.Count];
                        c1 = nav.Cell(hx, hz);
                        if (nav.ValidCell(c1))
                        {
                            nav.CellOwnerResident[c1] = (ushort)(p + 1);
                            for (int d = 0; d < 8; d++)
                            {
                                int n = nav.Neighbor(c1, d);
                                if (nav.ValidCell(n) && nav.CellOwnerResident[n] == 0)
                                {
                                    c2 = n;
                                    nav.CellOwnerResident[c2] = (ushort)(p + 1);
                                    break;
                                }
                            }
                        }
                    }
                    if (c2 < 0) c2 = c1;

                    var sp = states[v].Residents[p];
                    int tid = h.NextTerritoryId++;
                    h.Territories[h.TerritoryCount++] = new TerritoryNodeRecord
                    {
                        Id = tid,
                        OriginOwnerResident = p,
                        OriginOwnerProfile = sp.ProfileId ?? ("res_" + p),
                        ColorIndex = p % 12,
                        SuzerainFactionId = -1,
                        ParentTerritoryId = -1,
                        Sovereignty = SovereigntyKind.Sovereign,
                        Archetype = FactionKind.None,
                        CenterX = hx,
                        CenterZ = hz,
                        Radius = 1.0,
                        Cohesion = 100.0,
                        TributeRate = 0.0,
                        VisibilityMask = 0xFFFFFFFFu,
                        Active = true,
                        Cell1 = c1,
                        Cell2 = c2,
                        CellCount = 2
                    };
                }
            }
        }

        void TickAgriculture(int v, double minute, double hours, WeatherKind weather)
        {
            var st = states[v];
            if (st.AgriculturalPlots == null) return;
            double growthMult = (weather == WeatherKind.Snow || weather == WeatherKind.Heatwave) ? 0.25 : (weather == WeatherKind.Rain ? 1.4 : 1.0);

            for (int i = 0; i < st.AgriculturalPlotCount; i++)
            {
                if (!st.AgriculturalPlots[i].Active) continue;
                ref var plot = ref st.AgriculturalPlots[i];

                if (plot.Stage == CropGrowthStage.Seedling || plot.Stage == CropGrowthStage.Vegetative)
                {
                    if (plot.SoilMoisture > 0.05f)
                    {
                        plot.GrowthProgress += (float)(0.08 * growthMult * hours);
                        plot.SoilMoisture = Math.Max(0.0f, plot.SoilMoisture - (float)(0.03 * hours));
                        if (plot.Stage == CropGrowthStage.Seedling && plot.GrowthProgress >= 0.5f)
                        {
                            plot.Stage = CropGrowthStage.Vegetative;
                        }
                        else if (plot.Stage == CropGrowthStage.Vegetative && plot.GrowthProgress >= 1.0f)
                        {
                            plot.Stage = CropGrowthStage.GoldenRipe;
                            plot.RipeMinute = minute;
                            plot.RotDeadlineMinute = minute + 2880.0;
                        }
                    }
                }
                else if (plot.Stage == CropGrowthStage.GoldenRipe)
                {
                    if (minute >= plot.RotDeadlineMinute)
                    {
                        plot.Stage = CropGrowthStage.Withered;
                    }
                }
            }
        }

        void TickProcessingFacilities(int v, double minute, double hours)
        {
            var st = states[v];
            if (st.BakeryKitchenOwnership != null && st.BakeryKitchenOwnership.Constructed)
            {
                if (st.Food >= 1.0 && st.Water >= 0.5)
                {
                    st.Food -= 1.0;
                    st.Water -= 0.5;
                    st.Food = Math.Min(habitats[v].FoodCapacity, st.Food + 2.0);
                }
            }

            if (st.WaterFilterOwnership != null && st.WaterFilterOwnership.Constructed && st.WaterSources != null)
            {
                for (int i = 0; i < st.WaterSourceCount; i++)
                {
                    if (!st.WaterSources[i].Active) continue;
                    ref var src = ref st.WaterSources[i];
                    if (src.StoredRawVolume > 10.0 && src.NaturalPurity <= WaterPurity.StagnantBrackish)
                    {
                        double purify = Math.Min(src.StoredRawVolume, 15.0 * hours);
                        src.StoredRawVolume -= purify;
                        src.StoredTreatedVolume += purify;
                        src.TreatedPurity = WaterPurity.FreshPotable;
                        st.Water = Math.Min(habitats[v].WaterCapacity, st.Water + purify * 0.1);
                    }
                }
            }
        }

        void TickFaunaEcosystem(int v, double minute, double hours)
        {
            var st = states[v];
            if (st.Fauna == null || st.FaunaCount == 0) return;
            var nav = habitats[v].Navigation;
            int cohort = st.Residents.Length;

            for (int i = 0; i < st.FaunaCount; i++)
            {
                if (!st.Fauna[i].Active) continue;
                ref var f = ref st.Fauna[i];
                if (f.IsDead) continue;

                int nearestActor = -1;
                double nearestDist = double.PositiveInfinity;
                for (int p = 0; p < cohort; p++)
                {
                    var res = st.Residents[p];
                    if (!res.Alive || res.Departed) continue;
                    double d = Distance(f.X, f.Z, res.X, res.Z);
                    if (d < nearestDist)
                    {
                        nearestDist = d;
                        nearestActor = p;
                    }
                }

                if (nearestActor >= 0 && nearestDist < 10.0)
                {
                    f.ThreatActor = nearestActor;
                    f.FleeUntilMinute = minute + 5.0;
                    double dirX = f.X - st.Residents[nearestActor].X;
                    double dirZ = f.Z - st.Residents[nearestActor].Z;
                    double len = Math.Sqrt(dirX * dirX + dirZ * dirZ);
                    if (len > 0.001)
                    {
                        dirX /= len; dirZ /= len;
                        double targetX = f.X + dirX * (f.MaxSpeed * (rules.StepMinutes * 60.0));
                        double targetZ = f.Z + dirZ * (f.MaxSpeed * (rules.StepMinutes * 60.0));
                        int targetCell = nav != null ? nav.Cell(targetX, targetZ) : -1;
                        if (nav != null && nav.IsFaunaPassable(targetCell))
                        {
                            f.X = targetX;
                            f.Z = targetZ;
                            f.NavCell = targetCell;
                        }
                    }
                }
            }
        }

        public static double CalculateDynamicPrice(double basePrice, double supply, double demand)
        {
            double ratio = 1.0 + (demand - supply) / (Math.Max(supply, 1.0) * 2.0);
            return basePrice * Math.Max(0.25, Math.Min(4.0, ratio));
        }
    }
}

