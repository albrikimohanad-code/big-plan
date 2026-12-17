using System;
namespace WorldFoundation
{
    public sealed partial class SurvivalSimulation
    {
        bool Critical(SurvivorState s)=>s.Thirst>=rules.Social.CriticalNeed||s.Hunger>=rules.Social.CriticalNeed;
        double PickupMinimum(int v,int p,int r)=>Math.Min(rules.Social.MinimumUsefulPickup,Math.Max(.01,habitats[v].Resources[r].Kind==ResourceKind.Water?villageProfiles[v][p].WaterCarryCapacity:villageProfiles[v][p].FoodCarryCapacity));
        static int StockBucket(double amount,double minimum)=>amount<minimum?0:1+(int)Math.Floor(amount);
        void EndConversation(int v,int p,double minute)
        {
            var a=social[v].Agents[p];int q=a.Partner;a.Partner=-1;
            a.NextContact=Math.Max(a.NextContact,minute+rules.Social.ContactCooldownMinutes);
            if(states[v].Residents[p].Action==SurvivalAction.Talking)states[v].Residents[p].Action=SurvivalAction.Idle;
            if(q>=0)
            {
                var b=social[v].Agents[q];
                a.Relations[q].NextContactMinute=minute+rules.Social.PartnerCooldownMinutes;
                b.Relations[p].NextContactMinute=minute+rules.Social.PartnerCooldownMinutes;
                a.DispersalFromX=states[v].Residents[q].X;a.DispersalFromZ=states[v].Residents[q].Z;a.DispersalUntil=minute+5.0;
                b.DispersalFromX=states[v].Residents[p].X;b.DispersalFromZ=states[v].Residents[p].Z;b.DispersalUntil=minute+5.0;
                if(b.Partner==p)
                {
                    b.Partner=-1;
                    b.NextContact=Math.Max(b.NextContact,minute+rules.Social.ContactCooldownMinutes);
                    if(states[v].Residents[q].Action==SurvivalAction.Talking)states[v].Residents[q].Action=SurvivalAction.Idle;
                }
            }
        }
        bool ConsumeCarried(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var t=villageProfiles[v][p];bool drink=s.Thirst>=40-t.Prudence*.15&&s.Water>0,eat=s.Hunger>=45+t.Frugality*.15-t.Prudence*.1&&s.Food>0;
            if(!drink&&!eat)return false;
            EndConversation(v,p,minute);
            bool wasWorking=s.Action==SurvivalAction.Working;
            if(!wasWorking)social[v].Agents[p].TargetResource=-1;
            navigation[v].Cancel(p);
            if(drink)
            {
                if(minute<s.NauseaUntilMinute&&s.Action==SurvivalAction.SickNauseated)return false;
                double amount=Math.Min(s.Water,Math.Min(.5,s.Thirst/50));
                s.Water-=amount;
                s.Thirst=Math.Max(0,s.Thirst-amount*50);
                if(s.WaterToxicity>0)s.WaterToxicity=Math.Max(0,s.WaterToxicity-5.0*amount);
                if(!wasWorking)s.Action=SurvivalAction.Drinking;
            }
            else
            {
                double amount=Math.Min(s.Food,t.Frugality>=60?.5:1);
                s.Food-=amount;
                double mult=(s.Hunger>=70.0)?1.0:Math.Max(0.20,1.0-s.CountRecentMeals((byte)FoodCommodityKind.BakedBread)*0.25);
                s.Hunger=Math.Max(0,s.Hunger-amount*30.0*mult);
                s.RecordMeal((byte)FoodCommodityKind.BakedBread);
                s.PlantNutrition=Math.Min(100.0,s.PlantNutrition+35.0*amount);
                if(!wasWorking)s.Action=SurvivalAction.Eating;
            }
            return true;
        }
        bool NeedsSupply(int v,int p,ResourceKind kind)
        {
            var s=states[v].Residents[p];var t=villageProfiles[v][p];
            return kind==ResourceKind.Water?(t.WaterCarryCapacity>0?s.Water<Math.Min(.3,t.WaterCarryCapacity)-1e-9:s.Thirst>=40-t.Prudence*.15):(t.FoodCarryCapacity>0?s.Food<Math.Min(.5,t.FoodCarryCapacity)-1e-9:s.Hunger>=45+t.Frugality*.15-t.Prudence*.1);
        }
        bool NeedsAnySupply(int v,int p)=>NeedsSupply(v,p,ResourceKind.Water)||NeedsSupply(v,p,ResourceKind.Food);
        bool NeedsInformation(int v,int p,ResourceKind kind,double minute)
        {
            var s=states[v].Residents[p];return NeedsSupply(v,p,kind)&&KnownResource(v,p,kind,minute)<0;
        }
        bool ShouldAsk(int v,int p,int q,ResourceKind kind,double minute)
        {
            var rel=social[v].Agents[p].Relations[q];return NeedsInformation(v,p,kind,minute)&&minute>=(kind==ResourceKind.Water?rel.NextWaterQuestion:rel.NextFoodQuestion);
        }
        int UnsharedResource(int v,int p,int q)
        {
            var a=social[v].Agents[p];for(int r=0;r<a.Knowledge.Length;r++){var k=a.Knowledge[r];if(k.Evidence!=EvidenceKind.Unknown&&k.Quantity>0.05&&k.Origin!=q&&k.Hops<8&&a.Relations[q].SharedResources[r]<k.Revision)return r;}return -1;
        }
        bool CanTrade(int v,int p,int q)
        {
            var sp=states[v].Residents[p];var sq=states[v].Residents[q];
            bool pSF=sp.Food>=0.8&&(sp.Water<0.8||sp.Thirst>40),qSW=sq.Water>=0.8&&(sq.Food<0.8||sq.Hunger>40);
            if(pSF&&qSW)return true;
            bool pSW=sp.Water>=0.8&&(sp.Food<0.8||sp.Hunger>40),qSF=sq.Food>=0.8&&(sq.Water<0.8||sq.Thirst>40);
            if(pSW&&qSF)return true;
            if(sp.Coins>=0.5&&((sq.Food>=1.0&&(sp.Food<1.0||sp.Hunger>40))||(sq.Water>=1.0&&(sp.Water<1.0||sp.Thirst>40))))return true;
            if(sq.Coins>=0.5&&((sp.Food>=1.0&&(sp.Food<1.0||sp.Hunger>40))||(sp.Water>=1.0&&(sp.Water<1.0||sp.Thirst>40))))return true;
            return false;
        }
        bool ConversationPurpose(int v,int p,int q,double minute)
        {
            var a=social[v].Agents[p];var rel=a.Relations[q];var s=states[v].Residents[p];
            if(UnsharedResource(v,p,q)>=0)return true;
            if(CanTrade(v,p,q))return true;
            if((!rel.Spoke||Distance(s.X,s.Z,rel.LastConversationX,rel.LastConversationZ)>rules.Social.ConversationMetres*2)&&
                (ShouldAsk(v,p,q,ResourceKind.Water,minute)||ShouldAsk(v,p,q,ResourceKind.Food,minute)))return true;
            if(s.Thirst<=50&&s.Hunger<=50)
            {
                for(int n=0;n<a.Relations.Length;n++)if(n!=p&&n!=q){var claim=a.Relations[n];if(claim.Suspicion>35&&claim.AccusationOrigin!=q&&claim.AccusationHops<8&&(rel.SharedRumours==null||rel.SharedRumours[n]<claim.AccusationRevision))return true;}
            }
            return false;
        }
        bool CanGiveEmergencySupplies(int v,int p,int q)
        {
            var donor=states[v].Residents[p];var receiver=states[v].Residents[q];var rel=social[v].Agents[p].Relations[q];
            return villageProfiles[v][p].Generosity+rel.Trust-rel.Resentment>=100&&((receiver.Thirst>75&&receiver.Water<.1&&donor.Water>1)||(receiver.Hunger>75&&receiver.Food<.1&&donor.Food>1));
        }
        bool EmergencyPurpose(int v,int p,int q,double minute)=>CanGiveEmergencySupplies(v,p,q)||CanGiveEmergencySupplies(v,q,p)||Critical(states[v].Residents[p])&&(ShouldAsk(v,p,q,ResourceKind.Water,minute)||ShouldAsk(v,p,q,ResourceKind.Food,minute))||Critical(states[v].Residents[q])&&(ShouldAsk(v,q,p,ResourceKind.Water,minute)||ShouldAsk(v,q,p,ResourceKind.Food,minute));
        int ChooseContact(int v,int p,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];var t=villageProfiles[v][p];int best=-1;double score=0;
            int cohort=states[v].Residents.Length;
            for(int q=0;q<cohort;q++)if(q!=p)
            {
                var rel=a.Relations[q];var other=states[v].Residents[q];var oa=social[v].Agents[q];
                bool stressed=s.Thirst>50||s.Hunger>50||other.Thirst>50||other.Hunger>50;
                if(!other.Alive||other.IsPossessed||other.IsUnconscious||other.Action==SurvivalAction.SquadControlled||minute<rel.NextContactMinute||(Critical(s)||Critical(other))&&!EmergencyPurpose(v,p,q,minute)||!rel.Seen||minute-rel.LastSeenMinute>.15||other.Action==SurvivalAction.Talking||other.Action==SurvivalAction.Gathering||oa.Partner>=0||minute<oa.NextContact)continue;
                if(stressed&&!EmergencyPurpose(v,p,q,minute)&&!CanTrade(v,p,q)&&!ShouldAsk(v,p,q,ResourceKind.Water,minute)&&!ShouldAsk(v,p,q,ResourceKind.Food,minute))continue;
                if(!ConversationPurpose(v,p,q,minute)&&!CanGiveEmergencySupplies(v,p,q))continue;
                double need=NeedsAnySupply(v,p)?35:0;
                double tradeBonus=CanTrade(v,p,q)?30:0;
                double interest=t.Sociability*.45+need+tradeBonus+rel.Trust*.25+rel.Affinity*.2+rel.Suspicion*.2-rel.Resentment*.6-Distance(s.X,s.Z,rel.LastX,rel.LastZ);
                double roll=Roll(a)*100;
                if(roll<interest&&interest>score){score=interest;best=q;}
            }
            return best;
        }
        bool GoalStalled(int v,int p,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];
            if(Distance(s.X,s.Z,a.ProgressX,a.ProgressZ)>.25){a.ProgressX=s.X;a.ProgressZ=s.Z;a.LastProgressMinute=minute;}
            return minute>=a.GoalDeadline||minute-a.LastProgressMinute>=rules.Social.NoProgressMinutes;
        }
        bool ResourceKnownEmpty(int v,int p,double minute)
        {
            var a=social[v].Agents[p];if(a.TargetResource<0)return false;
            if(habitats[v].Resources[a.TargetResource].RenewalPerDay>0)return false;
            var k=a.Knowledge[a.TargetResource];
            return k.Evidence!=EvidenceKind.Unknown&&minute<k.RetryMinute;
        }
        void CancelGoal(int v,int p){navigation[v].Cancel(p);var a=social[v].Agents[p];a.TargetResource=-1;a.Partner=-1;states[v].Residents[p].Action=SurvivalAction.Idle;}
        int KnownResourceNeedingLabor(int v,int p,double minute)
        {
            var a=social[v].Agents[p];var s=states[v].Residents[p];int best=-1;double lowestStock=double.PositiveInfinity;
            bool prioritizeWater=s.Thirst>50;
            bool prioritizeFood=!prioritizeWater&&s.Hunger>50;
            if(prioritizeWater)
            {
                for(int r=0;r<a.Knowledge.Length;r++)
                {
                    var k=a.Knowledge[r];var site=habitats[v].Resources[r];
                    if(site.Kind!=ResourceKind.Water||site.RenewalPerDay<=0||minute<k.UnreachableUntil)continue;
                    if(k.Evidence!=EvidenceKind.Unknown&&k.Quantity<site.Capacity*.7&&k.Quantity<lowestStock)
                    {
                        lowestStock=k.Quantity;best=r;
                    }
                }
                if(best>=0)return best;
            }
            else if(prioritizeFood)
            {
                for(int r=0;r<a.Knowledge.Length;r++)
                {
                    var k=a.Knowledge[r];var site=habitats[v].Resources[r];
                    if(site.Kind!=ResourceKind.Food||site.RenewalPerDay<=0||minute<k.UnreachableUntil)continue;
                    if(k.Evidence!=EvidenceKind.Unknown&&k.Quantity<site.Capacity*.7&&k.Quantity<lowestStock)
                    {
                        lowestStock=k.Quantity;best=r;
                    }
                }
                if(best>=0)return best;
            }
            for(int r=0;r<a.Knowledge.Length;r++)
            {
                var k=a.Knowledge[r];var site=habitats[v].Resources[r];
                if(site.RenewalPerDay<=0)continue;
                if(k.Evidence!=EvidenceKind.Unknown&&minute>=k.UnreachableUntil&&minute>=k.RetryMinute)
                {
                    if(k.Quantity<site.Capacity*.7&&k.Quantity<lowestStock)
                    {
                        lowestStock=k.Quantity;best=r;
                    }
                }
            }
            return best;
        }
        void RestClearOfResources(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];var g=habitats[v].Navigation;bool inAccess=false;
            for(int r=0;r<a.Knowledge.Length;r++)if(a.Knowledge[r].Evidence!=EvidenceKind.Unknown&&Distance(s.X,s.Z,habitats[v].Resources[r].X,habitats[v].Resources[r].Z)<2)inAccess=true;
            if(inAccess)
            {
                int cell=g.Cell(s.X,s.Z),best=-1;double bestScore=-1;
                for(int dz=-4;dz<=4;dz++)for(int dx=-4;dx<=4;dx++)
                {
                    int x=cell%g.Width+dx,z=cell/g.Width+dz;
                    if(x<0||z<0||x>=g.Width||z>=g.Height)continue;
                    int c=z*g.Width+x;
                    if(!g.ValidCell(c)||!Visible(v,s.X,s.Z,g.X(c),g.Z(c),4.5))continue;
                    double distance=Distance(s.X,s.Z,g.X(c),g.Z(c));
                    if(distance<3||distance>4.5)continue;
                    double minOther=double.MaxValue;
                    for(int q=0;q<states[v].Residents.Length;q++)
                    {
                        if(q==p)continue;
                        var other=states[v].Residents[q];
                        if(!other.Alive||other.Departed)continue;
                        double od=Distance(other.X,other.Z,g.X(c),g.Z(c));
                        if(od<minOther)minOther=od;
                    }
                    if(minOther<1)continue;
                    double score=distance+Math.Min(minOther,6.0)*2.0;
                    if(score>bestScore){best=c;bestScore=score;}
                }
                if(best>=0){SetSocialDestination(v,p,SurvivalAction.Returning,g.X(best),g.Z(best),minute);return;}
            }
            s.Action=SurvivalAction.Resting;
            AmbientIdleWander(v,p,minute);
        }
        void TerminateContract(int v, int worker)
        {
            if (v < 0 || v >= social.Length || worker < 0 || worker >= social[v].Agents.Length) return;
            var a = social[v].Agents[worker];
            int emp = a.ContractEmployer >= 0 ? a.ContractEmployer : a.EmployerAgent;
            if (emp >= 0 && emp < social[v].Agents.Length)
            {
                var empAgent = social[v].Agents[emp];
                if (empAgent != null && empAgent.Employees != null)
                {
                    for (int ei = 0; ei < empAgent.EmployeeCount; ei++)
                    {
                        if (empAgent.Employees[ei] == worker)
                        {
                            for (int ej = ei; ej < empAgent.EmployeeCount - 1; ej++)
                                empAgent.Employees[ej] = empAgent.Employees[ej + 1];
                            empAgent.Employees[--empAgent.EmployeeCount] = -1;
                            break;
                        }
                    }
                }
            }
            a.ContractKind = LaborContractKind.None;
            a.ContractEmployer = -1;
            a.EmployerAgent = -1;
            a.ContractExpires = 0;
        }
        void DecideSocial(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(!s.Alive||s.Departed||s.IsUnconscious){if(a.Partner>=0)EndConversation(v,p,minute);return;}
            if(s.IsPossessed||a.IsPossessed)return;
            if(s.Action==SurvivalAction.Migrating||a.Migrating||s.Action==SurvivalAction.SquadControlled)return;
            var t=villageProfiles[v][p];s.MovedMetres=0;
            bool unpaidSkepticism=(a.ContractKind==LaborContractKind.None&&s.Thirst<=50&&s.Hunger<=50&&t.Cooperation<70.0);
            if(a.ContractKind!=LaborContractKind.None&&minute>=a.ContractExpires) TerminateContract(v, p);
            // Survival preempts every long-running activity, including a blocked route and a conversation.
            if(ConsumeCarried(v,p,minute))return;
            if((s.Hunger>50||s.Thirst>50)&&s.Action==SurvivalAction.Resting)CancelGoal(v,p);
            int cohort=states[v].Residents.Length;
            for(int q=0;q<cohort;q++)if(q!=p)
            {
                var other=states[v].Residents[q];
                if(!other.Alive&&!other.Buried&&Distance(s.X,s.Z,other.X,other.Z)<=rules.Social.ConversationMetres&&Visible(v,s.X,s.Z,other.X,other.Z,rules.Social.ConversationMetres))
                {
                    bool canLoot=(s.Hunger>60||s.Thirst>60||t.Frugality>50)&&(other.Food>0.001||other.Water>0.001);
                    if(canLoot)
                    {
                        double takeFood=Math.Min(other.Food,t.FoodCarryCapacity-s.Food);
                        double takeWater=Math.Min(other.Water,t.WaterCarryCapacity-s.Water);
                        if(takeFood>0.001||takeWater>0.001)
                        {
                            s.Food+=takeFood;other.Food-=takeFood;
                            s.Water+=takeWater;other.Water-=takeWater;
                            Log(v,p,-1,SocialEventKind.Looted,SocialReason.Need,minute,subject:q,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                            CancelGoal(v,p);
                        }
                    }
                    bool canBury=t.Cooperation>=40&&!Critical(s)&&s.Action!=SurvivalAction.ToWater&&s.Action!=SurvivalAction.ToFood;
                    if(canBury)
                    {
                        if(other.Food>0.001)
                        {
                            double takeExcess=Math.Min(other.Food,t.FoodCarryCapacity-s.Food);
                            s.Food+=takeExcess;other.Food-=takeExcess;
                            if(other.Food>0.001)
                            {
                                int site=-1;
                                for(int ri=0;ri<habitats[v].Resources.Length;ri++){if(habitats[v].Resources[ri].Kind==ResourceKind.Food){site=ri;break;}}
                                if(site>=0)social[v].Stock[site]=Math.Min(habitats[v].Resources[site].Capacity,social[v].Stock[site]+other.Food);
                                SumStocks(v);
                                other.Food=0;
                            }
                        }
                        if(other.Water>0.001)
                        {
                            double takeExcess=Math.Min(other.Water,t.WaterCarryCapacity-s.Water);
                            s.Water+=takeExcess;other.Water-=takeExcess;
                            if(other.Water>0.001)
                            {
                                int site=-1;
                                for(int ri=0;ri<habitats[v].Resources.Length;ri++){if(habitats[v].Resources[ri].Kind==ResourceKind.Water){site=ri;break;}}
                                if(site>=0)social[v].Stock[site]=Math.Min(habitats[v].Resources[site].Capacity,social[v].Stock[site]+other.Water);
                                SumStocks(v);
                                other.Water=0;
                            }
                        }
                        other.Buried=true;
                        s.Morale=Math.Min(100,s.Morale+5);
                        Log(v,p,-1,SocialEventKind.Buried,SocialReason.Compassion,minute,subject:q,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                        CancelGoal(v,p);
                    }
                    else
                    {
                        a.Relations[q].NextContactMinute=minute+rules.Social.EmptyRevisitMinutes;
                    }
                    if(ConsumeCarried(v,p,minute))return;
                }
            }
            bool urgent=Critical(s);
            if(urgent){if(s.Action==SurvivalAction.Talking&&(a.BusyUntil-minute>rules.Social.EmergencyConversationSeconds/60+1e-8||PreferredResource(v,p,minute)>=0)||s.Action==SurvivalAction.Approaching&&(a.Partner<0||!EmergencyPurpose(v,p,a.Partner,minute))){EndConversation(v,p,minute);CancelGoal(v,p);}if(a.PactPartner>=0){ClearPact(v,p,a.PactPartner);if(s.Action==SurvivalAction.Rendezvous)CancelGoal(v,p);}}
            if(a.PactPartner>=0&&minute>a.PactExpires){int q=a.PactPartner;Log(v,p,q,SocialEventKind.MissedMeeting,SocialReason.Promise,minute);a.Relations[q].Trust=Clamp(a.Relations[q].Trust-3,0,100);ClearPact(v,p,q);if(s.Action==SurvivalAction.Rendezvous)CancelGoal(v,p);}
            if(s.Action==SurvivalAction.Talking)
            {
                int q=a.Partner;if(q>=0&&states[v].Residents[q].Alive&&social[v].Agents[q].Partner==p&&minute<a.BusyUntil)return;
                EndConversation(v,p,minute);
            }
            if(!urgent&&s.Action==SurvivalAction.Idle&&minute<a.BusyUntil)return;
            if(s.Action==SurvivalAction.Working&&a.TargetResource>=0)
            {
                int r=a.TargetResource;
                if(!Visible(v,s.X,s.Z,habitats[v].Resources[r].X,habitats[v].Resources[r].Z,2.5)||s.Fatigue>=80||s.Hunger>=80||s.Thirst>=80)
                {
                    CancelGoal(v,p);
                    if(a.ClaimedResource==r)a.ClaimedResource=-1;
                }
                else if(minute<a.BusyUntil)return;
                else
                {
                    ObserveResource(v,p,r,minute);SumStocks(v);
                    s.Action=SurvivalAction.Gathering;
                    a.BusyUntil=minute+rules.Social.GatherSeconds/60;
                    return;
                }
            }
            if(s.Action==SurvivalAction.Gathering&&a.TargetResource>=0)
            {
                if(ResourceKnownEmpty(v,p,minute)||!Visible(v,s.X,s.Z,habitats[v].Resources[a.TargetResource].X,habitats[v].Resources[a.TargetResource].Z,1.6))CancelGoal(v,p);
                else if(minute<a.BusyUntil)return;
                else
                {
                    int r=a.TargetResource;var site=habitats[v].Resources[r];
                    bool isWaterSite=site.Kind==ResourceKind.Water;
                    bool isFoodSite=site.Kind==ResourceKind.Food;
                    bool vitalWorkPermitted=isWaterSite?(s.Fatigue<60&&s.Health>15&&s.Hunger<85):(s.Thirst<75&&s.Fatigue<60&&s.Health>15);
                    if(social[v].Stock[r]<=0.05&&site.RenewalPerDay>0&&vitalWorkPermitted)
                    {
                        s.Action=SurvivalAction.Working;
                        a.BusyUntil=minute+5.0;
                        if(t.Sociability<35&&t.Secrecy>50)a.ClaimedResource=r;
                        return;
                    }
                    if(site.Kind==ResourceKind.Water)
                    {
                        WaterPurity purity = WaterPurity.FreshPotable;
                        int owner = -1;
                        if(states[v].WaterSources != null)
                        {
                            for(int wsi=0;wsi<states[v].WaterSourceCount;wsi++)
                            {
                                if(states[v].WaterSources[wsi].Active && (states[v].WaterSources[wsi].SiteId == r || Distance(states[v].WaterSources[wsi].CenterX, states[v].WaterSources[wsi].CenterZ, site.X, site.Z) <= states[v].WaterSources[wsi].Radius + 2.0))
                                {
                                    purity = states[v].WaterSources[wsi].NaturalPurity;
                                    owner = states[v].WaterSources[wsi].ControllingOwner;
                                    break;
                                }
                            }
                        }

                        if(minute < s.NauseaUntilMinute && s.Action == SurvivalAction.SickNauseated)
                        {
                            CancelGoal(v, p);
                            return;
                        }

                        bool isCriticalThirst = s.Thirst >= 75.0;
                        if(owner >= 0 && owner != p && !isCriticalThirst)
                        {
                            CancelGoal(v, p);
                            return;
                        }

                        double personalNeed=s.Thirst/50.0;
                        if(personalNeed>0.001&&social[v].Stock[r]>0.001)
                        {
                            double drink=Math.Min(social[v].Stock[r],personalNeed);
                            if(purity == WaterPurity.Toxic || purity == WaterPurity.StagnantBrackish)
                            {
                                s.WaterToxicity = Math.Min(100.0, s.WaterToxicity + 20.0);
                                s.Health = Math.Max(1.0, s.Health - 10.0);
                                s.Thirst = Math.Min(100.0, s.Thirst + 10.0);
                                s.NauseaUntilMinute = minute + 60.0;
                                s.Action = SurvivalAction.SickNauseated;
                                social[v].Stock[r] -= drink;
                                CancelGoal(v, p);
                                return;
                            }
                            else
                            {
                                s.Thirst=Math.Max(0,s.Thirst-drink*50.0);
                                if(s.WaterToxicity > 0) s.WaterToxicity = Math.Max(0, s.WaterToxicity - 5.0 * drink);
                                social[v].Stock[r]-=drink;
                            }
                        }
                        double containerSpace=t.WaterCarryCapacity-s.Water;
                        if(containerSpace>0.001&&social[v].Stock[r]>0.001)
                        {
                            double fill=Math.Min(social[v].Stock[r],containerSpace);
                            if(fill>=PickupMinimum(v,p,r)||s.Water<0.3)
                            {
                                int emp=a.ContractEmployer;
                                if(a.ContractKind==LaborContractKind.ExploitedLabor&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(0.3,Math.Min(fill*0.20,containerSpace));
                                    double ownerShare=fill-workerShare;
                                    s.Water+=workerShare;social[v].Stock[r]-=fill;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(ownerShare,villageProfiles[v][emp].WaterCarryCapacity-empState.Water);
                                    empState.Water+=toEmp;
                                    double overflow=ownerShare-toEmp;if(overflow>0)states[v].Water+=overflow;
                                    double deltaResent=(0.20*(ownerShare/Math.Max(0.01,fill))*((100.0-villageProfiles[v][emp].Generosity)/100.0))*(1.0+t.Envy/100.0);
                                    a.Relations[emp].Resentment=Clamp(a.Relations[emp].Resentment+deltaResent,0,100);
                                    a.Relations[emp].Trust=Clamp(a.Relations[emp].Trust-0.35,0,100);
                                    a.BetrayalReadiness=Clamp(a.Relations[emp].Resentment*(1.0-a.Relations[emp].Trust/100.0),0,100);
                                }
                                else if(a.ContractKind==LaborContractKind.FairCooperation&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(fill*0.50,containerSpace);
                                    double partnerShare=fill-workerShare;
                                    s.Water+=workerShare;social[v].Stock[r]-=fill;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(partnerShare,villageProfiles[v][emp].WaterCarryCapacity-empState.Water);
                                    empState.Water+=toEmp;
                                    double overflow=partnerShare-toEmp;if(overflow>0)states[v].Water+=overflow;
                                }
                                else if(a.ContractKind==LaborContractKind.CharitableRelief&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(fill,containerSpace);
                                    s.Water+=workerShare;double leftover=fill-workerShare;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(leftover,villageProfiles[v][emp].WaterCarryCapacity-empState.Water);
                                    empState.Water+=toEmp;
                                    double donation=leftover-toEmp;if(donation>0)states[v].Water+=donation;
                                    social[v].Stock[r]-=fill;
                                }
                                else if(a.ContractKind==LaborContractKind.WageLabor&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    var empState=states[v].Residents[emp];
                                    if(empState.Coins>=0.5)
                                    {
                                        empState.Coins-=0.5;s.Coins+=0.5;
                                        double toEmp=Math.Min(fill,villageProfiles[v][emp].WaterCarryCapacity-empState.Water);
                                        empState.Water+=toEmp;
                                        double overflow=fill-toEmp;if(overflow>0)states[v].Water+=overflow;
                                        social[v].Stock[r]-=fill;
                                        var relEmp=a.Relations[emp];if(relEmp!=null){relEmp.Trust=Math.Min(100.0,relEmp.Trust+4.0);relEmp.Resentment=Math.Max(0.0,relEmp.Resentment-5.0);}
                                        var empAgent=social[v].Agents[emp];if(empAgent!=null&&empAgent.Relations[p]!=null){empAgent.Relations[p].Trust=Math.Min(100.0,empAgent.Relations[p].Trust+4.0);empAgent.Relations[p].Resentment=Math.Max(0.0,empAgent.Relations[p].Resentment-5.0);}
                                    }
                                    else
                                    {
                                        // Default on wages: worker keeps water to survive, penalty to trust and resentment, contract cancels symmetrically
                                        s.Water+=fill;
                                        social[v].Stock[r]-=fill;
                                        var relEmp=a.Relations[emp];if(relEmp!=null){relEmp.Trust=Math.Max(0.0,relEmp.Trust-15.0);relEmp.Resentment=Math.Min(100.0,relEmp.Resentment+25.0);}
                                        var empAgent=social[v].Agents[emp];if(empAgent!=null&&empAgent.Relations[p]!=null){empAgent.Relations[p].Trust=Math.Max(0.0,empAgent.Relations[p].Trust-15.0);empAgent.Relations[p].Resentment=Math.Min(100.0,empAgent.Relations[p].Resentment+25.0);}
                                        TerminateContract(v,p);
                                    }
                                }
                                else
                                {
                                    s.Water+=fill;
                                    social[v].Stock[r]-=fill;
                                }
                            }
                        }
                    }
                    else
                    {
                        double personalNeed=s.Hunger/30.0;
                        if(personalNeed>0.001&&social[v].Stock[r]>0.001)
                        {
                            double eat=Math.Min(social[v].Stock[r],personalNeed);
                            double mult=(s.Hunger>=70.0)?1.0:Math.Max(0.20,1.0-s.CountRecentMeals((byte)FoodCommodityKind.WildBerry)*0.25);
                            s.Hunger=Math.Max(0,s.Hunger-eat*30.0*mult);
                            s.RecordMeal((byte)FoodCommodityKind.WildBerry);
                            s.PlantNutrition=Math.Min(100.0,s.PlantNutrition+20.0*eat);
                            social[v].Stock[r]-=eat;
                        }
                        double containerSpace=t.FoodCarryCapacity-s.Food;
                        if(containerSpace>0.001&&social[v].Stock[r]>0.001)
                        {
                            double fill=Math.Min(social[v].Stock[r],containerSpace);
                            if(fill>=PickupMinimum(v,p,r)||s.Food<0.5)
                            {
                                int emp=a.ContractEmployer;
                                if(a.ContractKind==LaborContractKind.ExploitedLabor&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(0.3,Math.Min(fill*0.20,containerSpace));
                                    double ownerShare=fill-workerShare;
                                    s.Food+=workerShare;social[v].Stock[r]-=fill;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(ownerShare,villageProfiles[v][emp].FoodCarryCapacity-empState.Food);
                                    empState.Food+=toEmp;
                                    double overflow=ownerShare-toEmp;
                                    if(overflow>0)
                                    {
                                        if(states[v].HasPublicWarehouse&&states[v].WarehouseFoodStored<habitats[v].WarehouseFoodCapacity)
                                        {
                                            double toWh=Math.Min(overflow,habitats[v].WarehouseFoodCapacity-states[v].WarehouseFoodStored);
                                            states[v].WarehouseFoodStored+=toWh;
                                            overflow-=toWh;
                                        }
                                        if(overflow>0)social[v].Stock[r]=Math.Min(site.Capacity,social[v].Stock[r]+overflow);
                                    }
                                    double deltaResent=(0.20*(ownerShare/Math.Max(0.01,fill))*((100.0-villageProfiles[v][emp].Generosity)/100.0))*(1.0+t.Envy/100.0);
                                    a.Relations[emp].Resentment=Clamp(a.Relations[emp].Resentment+deltaResent,0,100);
                                    a.Relations[emp].Trust=Clamp(a.Relations[emp].Trust-0.35,0,100);
                                    a.BetrayalReadiness=Clamp(a.Relations[emp].Resentment*(1.0-a.Relations[emp].Trust/100.0),0,100);
                                }
                                else if(a.ContractKind==LaborContractKind.FairCooperation&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(fill*0.50,containerSpace);
                                    double partnerShare=fill-workerShare;
                                    s.Food+=workerShare;social[v].Stock[r]-=fill;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(partnerShare,villageProfiles[v][emp].FoodCarryCapacity-empState.Food);
                                    empState.Food+=toEmp;
                                    double overflow=partnerShare-toEmp;
                                    if(overflow>0)
                                    {
                                        if(states[v].HasPublicWarehouse&&states[v].WarehouseFoodStored<habitats[v].WarehouseFoodCapacity)
                                        {
                                            double toWh=Math.Min(overflow,habitats[v].WarehouseFoodCapacity-states[v].WarehouseFoodStored);
                                            states[v].WarehouseFoodStored+=toWh;
                                            overflow-=toWh;
                                        }
                                        if(overflow>0)social[v].Stock[r]=Math.Min(site.Capacity,social[v].Stock[r]+overflow);
                                    }
                                }
                                else if(a.ContractKind==LaborContractKind.CharitableRelief&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    double workerShare=Math.Min(fill,containerSpace);
                                    s.Food+=workerShare;double leftover=fill-workerShare;
                                    var empState=states[v].Residents[emp];
                                    double toEmp=Math.Min(leftover,villageProfiles[v][emp].FoodCarryCapacity-empState.Food);
                                    empState.Food+=toEmp;
                                    double donation=leftover-toEmp;
                                    if(donation>0)
                                    {
                                        if(states[v].HasPublicWarehouse&&states[v].WarehouseFoodStored<habitats[v].WarehouseFoodCapacity)
                                        {
                                            double toWh=Math.Min(donation,habitats[v].WarehouseFoodCapacity-states[v].WarehouseFoodStored);
                                            states[v].WarehouseFoodStored+=toWh;
                                            donation-=toWh;
                                        }
                                        if(donation>0)social[v].Stock[r]=Math.Min(site.Capacity,social[v].Stock[r]+donation);
                                    }
                                    social[v].Stock[r]-=fill;
                                }
                                else if(a.ContractKind==LaborContractKind.WageLabor&&emp>=0&&emp<cohort&&minute<a.ContractExpires)
                                {
                                    var empState=states[v].Residents[emp];
                                    if(empState.Coins>=0.5)
                                    {
                                        empState.Coins-=0.5;s.Coins+=0.5;
                                        double toEmp=Math.Min(fill,villageProfiles[v][emp].FoodCarryCapacity-empState.Food);
                                        empState.Food+=toEmp;
                                        double overflow=fill-toEmp;
                                        if(overflow>0)
                                        {
                                            if(states[v].HasPublicWarehouse&&states[v].WarehouseFoodStored<habitats[v].WarehouseFoodCapacity)
                                            {
                                                double toWh=Math.Min(overflow,habitats[v].WarehouseFoodCapacity-states[v].WarehouseFoodStored);
                                                states[v].WarehouseFoodStored+=toWh;
                                                overflow-=toWh;
                                            }
                                            if(overflow>0)social[v].Stock[r]=Math.Min(site.Capacity,social[v].Stock[r]+overflow);
                                        }
                                        social[v].Stock[r]-=fill;
                                        var relEmp=a.Relations[emp];if(relEmp!=null){relEmp.Trust=Math.Min(100.0,relEmp.Trust+4.0);relEmp.Resentment=Math.Max(0.0,relEmp.Resentment-5.0);}
                                        var empAgent=social[v].Agents[emp];if(empAgent!=null&&empAgent.Relations[p]!=null){empAgent.Relations[p].Trust=Math.Min(100.0,empAgent.Relations[p].Trust+4.0);empAgent.Relations[p].Resentment=Math.Max(0.0,empAgent.Relations[p].Resentment-5.0);}
                                    }
                                    else
                                    {
                                        // Default on wages: worker keeps food to survive, penalty to trust and resentment, contract cancels
                                        s.Food+=fill;
                                        social[v].Stock[r]-=fill;
                                        var relEmp=a.Relations[emp];if(relEmp!=null){relEmp.Trust=Math.Max(0.0,relEmp.Trust-15.0);relEmp.Resentment=Math.Min(100.0,relEmp.Resentment+25.0);}
                                        var empAgent=social[v].Agents[emp];if(empAgent!=null&&empAgent.Relations[p]!=null){empAgent.Relations[p].Trust=Math.Max(0.0,empAgent.Relations[p].Trust-15.0);empAgent.Relations[p].Resentment=Math.Min(100.0,empAgent.Relations[p].Resentment+25.0);}
                                        TerminateContract(v,p);
                                    }
                                }
                                else
                                {
                                    s.Food+=fill;
                                    social[v].Stock[r]-=fill;
                                }
                            }
                        }
                    }
                    ObserveResource(v,p,r,minute);SumStocks(v);
                    isWaterSite=site.Kind==ResourceKind.Water;
                    isFoodSite=site.Kind==ResourceKind.Food;
                    bool workPermitted=isWaterSite?(s.Fatigue<60&&s.Health>15&&s.Hunger<75):(s.Thirst<75&&s.Fatigue<60&&s.Health>15);
                    unpaidSkepticism=(a.ContractKind==LaborContractKind.None&&s.Thirst<=50&&s.Hunger<=50&&t.Cooperation<70.0);
                    if(site.RenewalPerDay>0&&workPermitted&&!unpaidSkepticism&&(social[v].Stock[r]<=0.05||t.Cooperation>=40&&social[v].Stock[r]<site.Capacity*.7||t.Sociability<35&&t.Secrecy>50||a.ContractKind!=LaborContractKind.None))
                    {
                        s.Action=SurvivalAction.Working;
                        a.BusyUntil=minute+5.0;
                        if(t.Sociability<35&&t.Secrecy>50)a.ClaimedResource=r;
                        return;
                    }
                    CancelGoal(v,p);
                    if(ConsumeCarried(v,p,minute))return;
                }
            }
            if(Traveling(s))
            {
                if(ResourceKnownEmpty(v,p,minute))CancelGoal(v,p);
                else if(GoalStalled(v,p,minute)){SocialBlocked(v,p,minute);navigation[v].Cancel(p);}
                else if(s.Action==SurvivalAction.Approaching)
                {
                    int q=a.Partner;var rel=q>=0?a.Relations[q]:null;
                    if(q<0||rel==null||minute-rel.LastSeenMinute>1){CancelGoal(v,p);}
                    else if(Distance(s.X,s.Z,states[v].Residents[q].X,states[v].Residents[q].Z)<=rules.Social.ConversationMetres&&Visible(v,s.X,s.Z,states[v].Residents[q].X,states[v].Residents[q].Z,rules.Social.ConversationMetres)){Meet(v,p,q,minute);return;}
                    else{if(Distance(a.DestinationX,a.DestinationZ,rel.LastX,rel.LastZ)>2){a.DestinationX=rel.LastX;a.DestinationZ=rel.LastZ;navigation[v].Cancel(p);}return;}
                }
                else if(s.Action==SurvivalAction.Searching&&(PreferredResource(v,p,minute)>=0||a.ReturningToPartner))CancelGoal(v,p);
                else return;
            }
            int resource=PreferredResource(v,p,minute);
            if(resource>=0&&(NeedsAnySupply(v,p)||(a.ReturningToPartner&&NeedsSupply(v,p,habitats[v].Resources[resource].Kind))))
            {
                var site=habitats[v].Resources[resource];
                SetSocialDestination(v,p,site.Kind==ResourceKind.Water?SurvivalAction.ToWater:SurvivalAction.ToFood,site.X,site.Z,minute,resource);
                return;
            }
            if(a.PactPartner>=0&&(a.ReturningToPartner||minute>=a.MeetingMinute)&&!urgent)
            {
                int q=a.PactPartner;
                if(q<0||!states[v].Residents[q].Alive){ClearPact(v,p,q);if(s.Action==SurvivalAction.Rendezvous)CancelGoal(v,p);}
                else
                {
                    var rel=a.Relations[q];
                    if(rel.Seen&&minute-rel.LastSeenMinute<.15&&Distance(s.X,s.Z,rel.LastX,rel.LastZ)<=rules.Social.ConversationMetres)
                    {Log(v,p,q,SocialEventKind.Returned,SocialReason.Promise,minute);ClearPact(v,p,q);Meet(v,p,q,minute);return;}
                    if(Distance(s.X,s.Z,a.MeetingX,a.MeetingZ)>1.5){SetSocialDestination(v,p,SurvivalAction.Rendezvous,a.MeetingX,a.MeetingZ,minute);return;}
                    if(!a.WaitingForPartner){a.WaitingForPartner=true;a.BusyUntil=minute+rules.Social.RendezvousWaitMinutes;}
                    if(minute<a.BusyUntil){s.Action=SurvivalAction.Resting;return;}ClearPact(v,p,q);
                }
            }
            if(resource>=0){var site=habitats[v].Resources[resource];SetSocialDestination(v,p,site.Kind==ResourceKind.Water?SurvivalAction.ToWater:SurvivalAction.ToFood,site.X,site.Z,minute,resource);return;}
            if(resource<0&&(s.Hunger>60||s.Thirst>60||villageProfiles[v][p].Frugality>50))
            {
                int bestCorpse=-1;double bestDist=double.PositiveInfinity;
                for(int q=0;q<cohort;q++)if(q!=p)
                {
                    var other=states[v].Residents[q];var rel=a.Relations[q];
                    if(!other.Alive&&!other.Buried&&rel.CorpseSeen&&(other.Food>0.05||other.Water>0.05)&&minute>=rel.NextContactMinute)
                    {
                        double d=Distance(s.X,s.Z,rel.LastX,rel.LastZ);
                        if(d<bestDist){bestDist=d;bestCorpse=q;}
                    }
                }
                if(bestCorpse>=0)
                {
                    var rel=a.Relations[bestCorpse];
                    SetSocialDestination(v,p,SurvivalAction.Searching,rel.LastX,rel.LastZ,minute);
                    return;
                }
            }
            if(minute>=a.DispersalUntil&&villageProfiles[v][p].Cooperation>=40&&s.Hunger<=50&&s.Thirst<=50&&!urgent&&a.PactPartner<0)
            {
                int bestCorpse=-1;double bestDist=double.PositiveInfinity;
                for(int q=0;q<cohort;q++)if(q!=p)
                {
                    var other=states[v].Residents[q];var rel=a.Relations[q];
                    if(!other.Alive&&!other.Buried&&rel.CorpseSeen&&minute>=rel.NextContactMinute)
                    {
                        double d=Distance(s.X,s.Z,rel.LastX,rel.LastZ);
                        if(d<bestDist){bestDist=d;bestCorpse=q;}
                    }
                }
                if(bestCorpse>=0)
                {
                    var rel=a.Relations[bestCorpse];
                    rel.NextContactMinute=minute+rules.Social.PartnerCooldownMinutes;
                    SetSocialDestination(v,p,SurvivalAction.Searching,rel.LastX,rel.LastZ,minute);
                    return;
                }
            }
            if(minute>=a.NextContact)
            {
                int other=ChooseContact(v,p,minute);a.NextContact=minute+rules.Social.ContactCooldownMinutes;
                if(other>=0){a.Partner=other;var rel=a.Relations[other];if(Distance(s.X,s.Z,rel.LastX,rel.LastZ)<=rules.Social.ConversationMetres)Meet(v,p,other,minute);else {SetSocialDestination(v,p,SurvivalAction.Approaching,rel.LastX,rel.LastZ,minute);if(urgent)a.GoalDeadline=minute+rules.Social.NoProgressMinutes;}return;}
            }
            if((s.Fatigue>65||s.Action==SurvivalAction.Resting&&s.Fatigue>30)&&!urgent&&s.Thirst<=50&&s.Hunger<=50){RestClearOfResources(v,p,minute);return;}
            unpaidSkepticism=(a.ContractKind==LaborContractKind.None&&s.Thirst<=50&&s.Hunger<=50&&villageProfiles[v][p].Cooperation<70.0);
            bool canLabor=s.Fatigue<60&&s.Health>15&&(!urgent||s.Thirst>50||s.Hunger>50)&&a.PactPartner<0&&!unpaidSkepticism;
            if((villageProfiles[v][p].Cooperation>=40||a.ContractKind!=LaborContractKind.None||s.Thirst>50||s.Hunger>50)&&canLabor)
            {
                int workSite=KnownResourceNeedingLabor(v,p,minute);
                if(workSite>=0)
                {
                    var site=habitats[v].Resources[workSite];
                    SetSocialDestination(v,p,site.Kind==ResourceKind.Water?SurvivalAction.ToWater:SurvivalAction.ToFood,site.X,site.Z,minute,workSite);
                    return;
                }
            }
            if(NeedsAnySupply(v,p)||s.Thirst>50||s.Hunger>50){Search(v,p,minute);return;}
            RestClearOfResources(v,p,minute);
        }

        public static DayPhase ResolveDayPhase(double minute) => ResolveDayPhase(minute, 0.0);
        public static DayPhase ResolveDayPhase(double minute, double wakeOffset)
        {
            double m = (minute - wakeOffset) % 1440.0;
            if (m < 0) m += 1440.0;
            if (m < 360.0) return DayPhase.NightSleep;
            if (m < 480.0) return DayPhase.Breakfast;
            if (m < 750.0) return DayPhase.MorningWork;
            if (m < 840.0) return DayPhase.Lunch;
            if (m < 1050.0) return DayPhase.AfternoonWork;
            if (m < 1200.0) return DayPhase.Market;
            if (m < 1320.0) return DayPhase.EveningSocial;
            return DayPhase.NightSleep;
        }

        public static double GetCircadianWakeMinute(int p, in SurvivorTraits profile)
        {
            if (profile == null) return 360.0;
            double endOffset = (profile.Endurance - 50.0) * -0.3;
            double pruOffset = (profile.Prudence - 50.0) * -0.4;
            int hash = (p * 17) % 31 - 15;
            double wake = 360.0 + endOffset + pruOffset + hash;
            return Math.Clamp(wake, 315.0, 420.0);
        }

        public static DayPhase ResolveAgentDayPhase(double minute, int p, in SurvivorTraits profile)
        {
            double wakeMin = GetCircadianWakeMinute(p, profile);
            double offset = wakeMin - 360.0;
            return ResolveDayPhase(minute, offset);
        }

        void DecideCircadian(int v,int p,double minute)
        {
            var s=states[v].Residents[p];
            var a=social[v].Agents[p];
            if(!s.Alive||s.Departed||s.IsUnconscious)return;
            if(s.IsPossessed||a.IsPossessed)return;
            if(s.Action==SurvivalAction.Migrating||a.Migrating||s.Action==SurvivalAction.SquadControlled)return;
            if(a.ContractKind!=LaborContractKind.None&&minute>=a.ContractExpires) TerminateContract(v, p);

            if(s.Action==SurvivalAction.WakingUp)
            {
                if(minute<s.WakingUpUntilMinute)
                {
                    return;
                }
                s.Action=SurvivalAction.Idle;
            }

            DayPhase phase = ResolveDayPhase(minute, s.CircadianWakeOffset);
            if(s.CurrentPhase!=phase)
            {
                bool wasSleeping = (s.CurrentPhase==DayPhase.NightSleep && phase!=DayPhase.NightSleep && (s.Action==SurvivalAction.Sleeping || s.Action==SurvivalAction.Resting));
                s.CurrentPhase=phase;
                s.PhaseEnteredMinute=minute;
                if((phase==DayPhase.Breakfast||phase==DayPhase.NightSleep)&&minute-s.LastMealMinute>=300)
                    s.MealsEatenToday=0;

                if(wasSleeping)
                {
                    s.Action=SurvivalAction.WakingUp;
                    s.WakingUpUntilMinute=minute+2.5;
                    navigation[v].Cancel(p);
                    return;
                }
            }

            if(phase==DayPhase.EveningSocial||phase==DayPhase.NightSleep)
            {
                CheckShelterProgression(v,p,minute);
            }

            bool acute=s.Hunger>75||s.Thirst>75||Critical(s);
            bool unsupplied=(s.Food<=0.05&&s.Water<=0.05&&KnownResource(v,p,ResourceKind.Water,minute)<0&&KnownResource(v,p,ResourceKind.Food,minute)<0);
            if(acute||unsupplied)
            {
                DecideSocial(v,p,minute);
                return;
            }

            var profile=villageProfiles[v][p];
            if(s.Action==SurvivalAction.Sleeping&&s.Fatigue>15.0&&!acute&&(phase==DayPhase.NightSleep||profile.IsNightGuard))
            {
                return;
            }

            double darkness=world.IsDaylight?0.0:1.0;
            var shelter=s.CurrentShelter!=ShelterKind.RoughGround?s.CurrentShelter:profile.AssignedShelter;
            double shelterQuality=shelter==ShelterKind.House?15.0:shelter==ShelterKind.Camp?8.0:shelter==ShelterKind.Bedroll?3.0:0.0;
            double sVital=(s.Hunger>=75.0||s.Thirst>=75.0)?0.15:1.0;
            double uSleep=((s.Fatigue/100.0)*(s.Fatigue/100.0)*65.0+darkness*25.0+Math.Max(0.0,16.0-s.LastAirTemperature)*1.2+shelterQuality)*sVital;
            if(profile.IsNightGuard)
            {
                if(!world.IsDaylight&&s.Fatigue<=85.0)uSleep*=0.25;
                else if(world.IsDaylight&&s.Fatigue>=30.0)uSleep+=40.0;
            }
            if(shelter!=ShelterKind.RoughGround&&(s.BodyTemperature<36.0||s.BodyTemperature>38.2||s.LastWeather==WeatherKind.Snow||s.LastWeather==WeatherKind.Heatwave))
            {
                uSleep+=45.0;
            }

            double capWater=profile.WaterCarryCapacity>0?profile.WaterCarryCapacity:1.0;
            double capFood=profile.FoodCarryCapacity>0?profile.FoodCarryCapacity:1.0;
            double uWater=Math.Pow(s.Thirst/100.0,3.0)*120.0+(1.0-Math.Min(1.0,s.Water/capWater))*25.0;
            double uFood=Math.Pow(s.Hunger/100.0,3.0)*100.0+(1.0-Math.Min(1.0,s.Food/capFood))*20.0;

            double totalCap=Math.Max(0.1,profile.FoodCarryCapacity+profile.WaterCarryCapacity);
            double carriedRatio=Math.Min(1.0,(s.Food+s.Water)/totalCap);
            double contractDuty=(a.ContractKind!=LaborContractKind.None&&minute<a.ContractExpires)?40.0:0.0;
            double uWork=((world.IsDaylight?35.0:0.0)+(1.0-carriedRatio)*30.0+contractDuty)*(1.0-s.Fatigue/100.0);
            if(profile.IsNightGuard&&world.IsDaylight&&s.Fatigue>=30.0)uWork*=0.1;

            double uPatrol=0.0;
            // Night guards must stand down when critically fatigued (>= 90) — survival first.
            if(profile.IsNightGuard&&s.Fatigue<90.0)uPatrol=Math.Max(0.0,darkness*60.0+profile.Endurance*0.25-s.Fatigue*0.5);

            // Causal Stay Appeal vs Migration Push Factors
            double stayAppeal=0.0;
            if(shelter==ShelterKind.House)stayAppeal+=45.0;
            else if(shelter==ShelterKind.Camp)stayAppeal+=15.0;
            else if(shelter==ShelterKind.Bedroll)stayAppeal+=5.0;
            double storedWealth=s.HomeStoredFood+s.HomeStoredWater+s.Food+s.Water;
            stayAppeal+=Math.Min(35.0,storedWealth*2.5);
            if(a.OwnedResource>=0)stayAppeal+=40.0;
            if(a.ContractKind!=LaborContractKind.None&&minute<a.ContractExpires)stayAppeal+=25.0;
            if(a.EmployeeCount>0)stayAppeal+=20.0;
            if(s.ColdDamage==0&&s.HeatDamage==0&&s.BodyTemperature>=36.0&&s.BodyTemperature<=37.8)stayAppeal+=20.0;

            double pushFactor=0.0;
            bool homeless=(shelter==ShelterKind.RoughGround);
            bool harshClimate=(s.LastAirTemperature<14.0||s.LastAirTemperature>32.0||s.LastWeather==WeatherKind.Snow||s.LastWeather==WeatherKind.Heatwave||s.LastWeather==WeatherKind.Storm);
            if(homeless&&harshClimate)pushFactor+=70.0;
            if(s.ColdDamage>0||s.HeatDamage>0||s.BodyTemperature<35.2||s.BodyTemperature>38.8)pushFactor+=80.0;
            if((s.Hunger>60.0||s.Thirst>60.0)&&s.Food<0.2&&s.Water<0.2&&s.HomeStoredFood<0.2&&s.HomeStoredWater<0.2)pushFactor+=45.0;
            if(a.Desperation>=50.0)pushFactor+=a.Desperation*0.8;

            var geo=world.Villages[villageIndices[v]].Definition.Geography;
            int bestTarget=-1;
            double bestAppeal=double.NegativeInfinity;
            if(geo.RoadConnections!=null&&geo.RoadConnections.Count>0)
            {
                for(int ri=0;ri<geo.RoadConnections.Count;ri++)
                {
                    string targetId=geo.RoadConnections[ri];
                    int tvIndex=-1;
                    for(int vi=0;vi<world.Villages.Count;vi++)
                    {
                        if(world.Villages[vi].Definition.Id==targetId)
                        {
                            tvIndex=vi;
                            break;
                        }
                    }
                    if(tvIndex>=0)
                    {
                        var tdef=world.Villages[tvIndex].Definition;
                        double appeal=50.0+(30.0-Math.Abs(tdef.MeanTemperature-22.0))*2.0+(tdef.Geography.HasFreshWater?20.0:-20.0);
                        if(appeal>bestAppeal){bestAppeal=appeal;bestTarget=tvIndex;}
                    }
                }
            }

            double uMigrate=0.0;
            if(bestTarget>=0&&a.ContractKind==LaborContractKind.None)
            {
                double netMigrationUrge=pushFactor-stayAppeal+(bestAppeal-50.0);
                if((pushFactor>10.0&&netMigrationUrge>=35.0)||a.Desperation>=75.0)
                {
                    uMigrate=130.0+netMigrationUrge;
                }
            }

            double uRevolt=(states[v].RevoltActive||(states[v].WarehouseResentment>=140.0&&(s.Hunger>60.0||s.Thirst>60.0||a.WarehouseResentment>0)))?150.0:0.0;

            if(uRevolt>0&&(states[v].RevoltActive||states[v].WarehouseResentment>=140.0))
            {
                s.Action=SurvivalAction.Revolting;
                navigation[v].Cancel(p);
                return;
            }

            if(uMigrate>=75.0&&!a.Migrating&&bestTarget>=0)
            {
                a.MigrationTargetVillage=bestTarget;
                var tdef=world.Villages[bestTarget].Definition;
                double dirX=tdef.Geography.MapXKm-geo.MapXKm;
                double dirZ=tdef.Geography.MapYKm-geo.MapYKm;
                        double len=Math.Sqrt(dirX*dirX+dirZ*dirZ);
                        if(len<1e-6){dirX=1.0;dirZ=0.0;}else{dirX/=len;dirZ/=len;}
                        var grid=habitats[v].Navigation;
                        double cx=grid.OriginX+grid.Width*grid.CellSize*0.5;
                        double cz=grid.OriginZ+grid.Height*grid.CellSize*0.5;
                        double r=Math.Min(grid.Width,grid.Height)*grid.CellSize*0.45;
                        bool hasExitGate=states[v].ExitX!=0||states[v].ExitZ!=0;
                        double exitX=hasExitGate?states[v].ExitX:cx+dirX*r;
                        double exitZ=hasExitGate?states[v].ExitZ:cz+dirZ*r;
                        int cell=grid.Cell(exitX,exitZ);
                        if(cell<0||!grid.ValidCell(cell))
                        {
                            for(int rDist=1;rDist<=8;rDist++)
                            {
                                for(int dx=-rDist;dx<=rDist;dx++)
                                {
                                    for(int dz=-rDist;dz<=rDist;dz++)
                                    {
                                        int c=grid.Cell(exitX+dx*grid.CellSize,exitZ+dz*grid.CellSize);
                                        if(grid.ValidCell(c)){cell=c;break;}
                                    }
                                    if(grid.ValidCell(cell))break;
                                }
                                if(grid.ValidCell(cell))break;
                            }
                        }
                        if(grid.ValidCell(cell))
                        {
                            double targetX=grid.X(cell);
                            double targetZ=grid.Z(cell);
                            if(Distance(s.X,s.Z,targetX,targetZ)<=2.0||((states[v].ExitX!=0||states[v].ExitZ!=0)&&Distance(s.X,s.Z,states[v].ExitX,states[v].ExitZ)<=2.5))
                            {
                                s.Action=SurvivalAction.Migrating;
                                SocialArrival(v,p,minute);
                                return;
                            }
                            SetSocialDestination(v,p,SurvivalAction.Migrating,targetX,targetZ,minute);
                            return;
                        }
            }

            if((uWater>80.0||uFood>80.0)&&(uWater>uSleep||uFood>uSleep))
            {
                DecideSocial(v,p,minute);
                AmbientIdleWander(v,p,minute);
                return;
            }

            if(profile.IsNightGuard&&uPatrol>uSleep&&uPatrol>uWork)
            {
                DecideNightSleep(v,p,minute);
                AmbientIdleWander(v,p,minute);
                return;
            }

            if(uSleep>uWork&&uSleep>uWater&&uSleep>uFood&&(phase==DayPhase.NightSleep||s.Fatigue>65.0||(!world.IsDaylight&&phase!=DayPhase.EveningSocial&&phase!=DayPhase.Market)||(profile.IsNightGuard&&world.IsDaylight&&s.Fatigue>=30.0)))
            {
                DecideNightSleep(v,p,minute);
                AmbientIdleWander(v,p,minute);
                return;
            }

            switch(phase)
            {
                case DayPhase.NightSleep:
                    DecideNightSleep(v,p,minute);
                    break;
                case DayPhase.Breakfast:
                    DecideMeal(v,p,minute,1);
                    break;
                case DayPhase.MorningWork:
                    if(profile.IsNightGuard&&s.Fatigue>=30.0)
                    {
                        DecideNightSleep(v,p,minute);
                        break;
                    }
                    DecideWorkShift(v,p,minute);
                    break;
                case DayPhase.Lunch:
                    DecideMeal(v,p,minute,2);
                    break;
                case DayPhase.AfternoonWork:
                    if(profile.IsNightGuard&&s.Fatigue>=50.0)
                    {
                        DecideNightSleep(v,p,minute);
                        break;
                    }
                    DecideWorkShift(v,p,minute);
                    break;
                case DayPhase.Market:
                    DecideMarket(v,p,minute);
                    break;
                case DayPhase.EveningSocial:
                    DecideEveningSocial(v,p,minute);
                    break;
                default:
                    DecideSocial(v,p,minute);
                    break;
            }
            // AmbientIdleWander(v,p,minute);
        }

        void AmbientIdleWander(int v, int p, double minute)
        {
            var s = states[v].Residents[p];
            if (!s.Alive || s.Departed || s.IsUnconscious || s.IsPossessed || s.Action == SurvivalAction.SquadControlled) return;
            if (s.Action != SurvivalAction.Idle && s.Action != SurvivalAction.Resting) return;
            if (minute < s.NextIdleWanderMinute) return;
            s.NextIdleWanderMinute = minute + 0.35 + ((p * 17) % 7) * 0.05;

            var nav = habitats[v].Navigation;
            if (nav == null) return;
            int curCell = nav.Cell(s.X, s.Z);
            if (!nav.ValidCell(curCell)) return;

            var plc = habitats[v].Placements[p];
            double anchorX = plc.ShelterX != 0 ? plc.ShelterX : plc.HomeX;
            double anchorZ = plc.ShelterZ != 0 ? plc.ShelterZ : plc.HomeZ;

            int dir = (int)((minute * 13 + p * 7) % 8);
            int targetCell = nav.Neighbor(curCell, dir);
            if (nav.ValidCell(targetCell))
            {
                if (nav.CellOwnerResident != null && nav.CellOwnerResident[targetCell] != 0 && nav.CellOwnerResident[targetCell] != (ushort)(p + 1)) return;
                double tx = nav.X(targetCell);
                double tz = nav.Z(targetCell);
                if (Distance(tx, tz, anchorX, anchorZ) <= 3.0)
                {
                    SetSocialDestination(v, p, s.Action, tx, tz, minute);
                }
            }
        }

        void CheckShelterProgression(int v,int p,double minute)
        {
            var s=states[v].Residents[p];
            if(s.CurrentShelter==ShelterKind.RoughGround)
            {
                if(states[v].VacantHouses>0)
                {
                    states[v].VacantHouses--;
                    s.CurrentShelter=ShelterKind.House;
                    ExpandResidentTerritoryCells(v, p, 25);
                    Log(v,p,-1,SocialEventKind.ShelterUpgraded,SocialReason.Relief,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                }
                else if(states[v].VacantCamps>0)
                {
                    states[v].VacantCamps--;
                    s.CurrentShelter=ShelterKind.Camp;
                    ExpandResidentTerritoryCells(v, p, 9);
                    Log(v,p,-1,SocialEventKind.ShelterUpgraded,SocialReason.Relief,minute,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                }
            }
        }

        void CheckCivicInfrastructureProgression(int v,int p,double minute)
        {
            // Passive occupancy only: civic infrastructure (Markets, Silos, Warehouses) is authored in the scene via BuildingAuthoring.
            // Residents do not autonomously construct buildings or deduct coins for infrastructure.
        }

        void DecideNightSleep(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(s.IsPossessed||a.IsPossessed||s.IsUnconscious||s.Action==SurvivalAction.SquadControlled)return;
            CheckShelterProgression(v,p,minute);
            var profile=villageProfiles[v][p];var place=habitats[v].Placements[p];
            if(profile.IsNightGuard&&(!world.IsDaylight||s.CurrentPhase==DayPhase.NightSleep)&&s.Fatigue<85.0)
            {
                if(a.PatrolFromX==0&&a.PatrolFromZ==0&&a.PatrolToX==0&&a.PatrolToZ==0)
                {
                    double mx=habitats[v].MarketX,mz=habitats[v].MarketZ;
                    if(mx==0&&mz==0){mx=place.HomeX;mz=place.HomeZ;}
                    a.PatrolFromX=mx-8.0;a.PatrolFromZ=mz-8.0;a.PatrolToX=mx+8.0;a.PatrolToZ=mz+8.0;
                }
                double targetX=a.PatrolLeg==0?a.PatrolFromX:a.PatrolToX;
                double targetZ=a.PatrolLeg==0?a.PatrolFromZ:a.PatrolToZ;
                if(Distance(s.X,s.Z,targetX,targetZ)<=1.5)
                {
                    a.PatrolLeg=1-a.PatrolLeg;
                    targetX=a.PatrolLeg==0?a.PatrolFromX:a.PatrolToX;
                    targetZ=a.PatrolLeg==0?a.PatrolFromZ:a.PatrolToZ;
                }
                if(s.Action!=SurvivalAction.Patrolling||Distance(a.DestinationX,a.DestinationZ,targetX,targetZ)>0.5)
                {
                    SetSocialDestination(v,p,SurvivalAction.Patrolling,targetX,targetZ,minute);
                }
                return;
            }

            double sx=place.ShelterX,sz=place.ShelterZ;
            if(sx==0&&sz==0){sx=place.HomeX;sz=place.HomeZ;}
            if(Distance(s.X,s.Z,sx,sz)>1.5)
            {
                if(s.Action!=SurvivalAction.ToShelter||Distance(a.DestinationX,a.DestinationZ,sx,sz)>0.5)
                {
                    SetSocialDestination(v,p,SurvivalAction.ToShelter,sx,sz,minute);
                }
                return;
            }
            var effShelter=s.CurrentShelter!=ShelterKind.RoughGround?s.CurrentShelter:profile.AssignedShelter;
            if(effShelter==ShelterKind.House)
            {
                if(s.Food>1.5&&s.HomeStoredFood<profile.StorageCapacity)
                {
                    double store=Math.Min(s.Food-1.0,profile.StorageCapacity-s.HomeStoredFood);
                    s.Food-=store;s.HomeStoredFood+=store;
                }
                if(s.Water>1.5&&s.HomeStoredWater<profile.StorageCapacity)
                {
                    double store=Math.Min(s.Water-1.0,profile.StorageCapacity-s.HomeStoredWater);
                    s.Water-=store;s.HomeStoredWater+=store;
                }
            }
            s.Action=SurvivalAction.Sleeping;
            navigation[v].Cancel(p);
        }

        void DecideMeal(int v,int p,double minute,int mealNumber)
        {
            var s=states[v].Residents[p];
            if(s.IsPossessed||s.IsUnconscious)return;
            var profile=villageProfiles[v][p];var place=habitats[v].Placements[p];
            var effShelter=s.CurrentShelter!=ShelterKind.RoughGround?s.CurrentShelter:profile.AssignedShelter;
            if(effShelter==ShelterKind.House)
            {
                double sx=place.ShelterX!=0?place.ShelterX:place.HomeX;
                double sz=place.ShelterZ!=0?place.ShelterZ:place.HomeZ;
                if(Distance(s.X,s.Z,sx,sz)<=2.5)
                {
                    if(s.Food<1.0&&s.HomeStoredFood>0)
                    {
                        double take=Math.Min(profile.FoodCarryCapacity-s.Food,Math.Min(1.0,s.HomeStoredFood));
                        s.Food+=take;s.HomeStoredFood-=take;
                    }
                    if(s.Water<1.0&&s.HomeStoredWater>0)
                    {
                        double take=Math.Min(profile.WaterCarryCapacity-s.Water,Math.Min(1.0,s.HomeStoredWater));
                        s.Water+=take;s.HomeStoredWater-=take;
                    }
                }
            }
            if(states[v].HasPublicWarehouse&&!states[v].WarehouseLocked)
            {
                if(s.Food<0.5&&states[v].WarehouseFoodStored>0)
                {
                    double ration=Math.Min(1.0,Math.Min(profile.FoodCarryCapacity-s.Food,states[v].WarehouseFoodStored));
                    s.Food+=ration;states[v].WarehouseFoodStored-=ration;
                }
                if(s.Water<0.5&&states[v].WarehouseWaterStored>0)
                {
                    double ration=Math.Min(1.0,Math.Min(profile.WaterCarryCapacity-s.Water,states[v].WarehouseWaterStored));
                    s.Water+=ration;states[v].WarehouseWaterStored-=ration;
                }
            }
            else if(states[v].HasPublicWarehouse&&states[v].WarehouseLocked)
            {
                if(s.Food<0.5&&states[v].WarehouseFoodStored>0)
                {
                    var ap=social[v].Agents[p];
                    ap.WarehouseResentment=Math.Min(1000.0,ap.WarehouseResentment+20.0);
                }
            }
            double hungerThreshold=mealNumber==1?20.0:mealNumber==2?30.0:35.0;
            double thirstThreshold=mealNumber==1?20.0:mealNumber==2?30.0:35.0;
            bool ateOrDrank=false;
            if(s.Food>0&&s.Hunger>=hungerThreshold)
            {
                double amt=Math.Min(s.Food,profile.Frugality>=60?0.5:1.0);
                s.Food-=amt;
                double mult=(s.Hunger>=70.0)?1.0:Math.Max(0.20,1.0-s.CountRecentMeals((byte)FoodCommodityKind.BakedBread)*0.25);
                s.Hunger=Math.Max(0,s.Hunger-amt*30.0*mult);
                s.RecordMeal((byte)FoodCommodityKind.BakedBread);
                s.PlantNutrition=Math.Min(100.0,s.PlantNutrition+35.0*amt);
                ateOrDrank=true;
            }
            if(s.Water>0&&s.Thirst>=thirstThreshold)
            {
                double amt=Math.Min(s.Water,0.5);
                s.Water-=amt;s.Thirst=Math.Max(0,s.Thirst-amt*50.0);
                ateOrDrank=true;
            }
            if(ateOrDrank)
            {
                s.Action=SurvivalAction.EatingMeal;
                s.MealsEatenToday++;
                s.LastMealMinute=minute;
                navigation[v].Cancel(p);
                return;
            }
            if(mealNumber==2&&s.Fatigue>40)
            {
                s.Action=SurvivalAction.Resting;
                navigation[v].Cancel(p);
                return;
            }
            DecideSocial(v,p,minute);
        }

        void DecideWorkShift(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(s.IsPossessed||a.IsPossessed||s.IsUnconscious||s.Action==SurvivalAction.SquadControlled)return;
            int cohort=states[v].Residents.Length;
            if(a.ContractKind==LaborContractKind.ExploitedLabor&&a.ContractEmployer>=0&&a.ContractEmployer<cohort)
            {
                int emp=a.ContractEmployer;
                var empState=states[v].Residents[emp];
                var empAgent=social[v].Agents[emp];
                double powerEmp=empState.Health*0.4+villageProfiles[v][emp].Endurance*0.3+(empState.Food+empState.Water)*4.0+(empAgent.OwnedResource>=0?25.0:0.0)+empAgent.EmployeeCount*10.0;
                double powerP=s.Health*0.4+villageProfiles[v][p].Endurance*0.3+(s.Food+s.Water)*4.0+(a.OwnedResource>=0?25.0:0.0)+a.EmployeeCount*10.0;
                if(a.BetrayalReadiness>70.0&&(powerEmp<powerP||empState.Health<40.0))
                {
                    a.ContractKind=LaborContractKind.None;
                    a.ContractEmployer=-1;
                    a.EmployerAgent=-1;
                    int reclaimed=a.TargetResource>=0?a.TargetResource:empAgent.OwnedResource;
                    if(reclaimed>=0){a.ClaimedResource=reclaimed;a.OwnedResource=reclaimed;}
                    for(int ei=0;ei<empAgent.EmployeeCount;ei++)
                    {
                        if(empAgent.Employees[ei]==p)
                        {
                            for(int ej=ei;ej<empAgent.EmployeeCount-1;ej++)empAgent.Employees[ej]=empAgent.Employees[ej+1];
                            empAgent.Employees[--empAgent.EmployeeCount]=-1;
                            break;
                        }
                    }
                    s.Morale=Math.Min(100.0,s.Morale+15.0);
                    Log(v,p,emp,SocialEventKind.ExploitationRebellion,SocialReason.Rebellion,minute,reclaimed,evidence:EvidenceKind.Witnessed,confidence:100,origin:p);
                    CancelGoal(v,p);
                    return;
                }
            }
            int workSite=a.OwnedResource>=0?a.OwnedResource:a.ClaimedResource;
            if(workSite<0&&a.ContractKind!=LaborContractKind.None&&a.TargetResource>=0&&minute<a.ContractExpires)
            {
                workSite=a.TargetResource;
            }
            if(workSite<0&&a.EmployerAgent>=0&&a.EmployerAgent<social[v].Agents.Length)
            {
                var empAgent=social[v].Agents[a.EmployerAgent];
                if(empAgent.OwnedResource>=0)workSite=empAgent.OwnedResource;
                else if(empAgent.ClaimedResource>=0)workSite=empAgent.ClaimedResource;
            }
            if(workSite<0)
            {
                workSite=KnownResourceNeedingLabor(v,p,minute);
            }
            if(workSite>=0&&workSite<habitats[v].Resources.Length)
            {
                var site=habitats[v].Resources[workSite];
                if(Distance(s.X,s.Z,site.X,site.Z)>2.0)
                {
                    if(s.Action!=SurvivalAction.Approaching||Distance(a.DestinationX,a.DestinationZ,site.X,site.Z)>0.5)
                    {
                        SetSocialDestination(v,p,SurvivalAction.Approaching,site.X,site.Z,minute,workSite);
                    }
                }
                else
                {
                    if((s.Action==SurvivalAction.Working||s.Action==SurvivalAction.Gathering)&&minute>=a.BusyUntil)
                    {
                        DecideSocial(v,p,minute);
                        return;
                    }
                    if(s.Action==SurvivalAction.Gathering&&minute<a.BusyUntil)
                    {
                        return;
                    }
                    s.Action=SurvivalAction.Working;
                    a.TargetResource=workSite;
                    navigation[v].Cancel(p);
                }
                return;
            }
            DecideSocial(v,p,minute);
        }

        void DecideMarket(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(s.IsPossessed||a.IsPossessed||s.IsUnconscious||s.Action==SurvivalAction.SquadControlled)return;
            double mx=habitats[v].MarketX,mz=habitats[v].MarketZ;
            if(mx==0&&mz==0){mx=habitats[v].Placements[p].HomeX;mz=habitats[v].Placements[p].HomeZ;}
            if(Distance(s.X,s.Z,mx,mz)>3.0)
            {
                if(s.Action!=SurvivalAction.ToMarket||Distance(a.DestinationX,a.DestinationZ,mx,mz)>0.5)
                {
                    SetSocialDestination(v,p,SurvivalAction.ToMarket,mx,mz,minute);
                }
                return;
            }
            s.Action=SurvivalAction.Trading;
            navigation[v].Cancel(p);
            CheckCivicInfrastructureProgression(v,p,minute);
            if((s.Food>0&&s.Hunger>=35.0)||(s.Water>0&&s.Thirst>=35.0))
            {
                if(s.Food>0&&s.Hunger>=35.0)
                {
                    double amt=Math.Min(s.Food,villageProfiles[v][p].Frugality>=60?0.5:1.0);
                    s.Food-=amt;
                    double mult=(s.Hunger>=70.0)?1.0:Math.Max(0.20,1.0-s.CountRecentMeals((byte)FoodCommodityKind.BakedBread)*0.25);
                    s.Hunger=Math.Max(0,s.Hunger-amt*30.0*mult);
                    s.RecordMeal((byte)FoodCommodityKind.BakedBread);
                    s.PlantNutrition=Math.Min(100.0,s.PlantNutrition+35.0*amt);
                }
                if(s.Water>0&&s.Thirst>=35.0)
                {
                    double amt=Math.Min(s.Water,0.5);
                    s.Water-=amt;s.Thirst=Math.Max(0,s.Thirst-amt*50.0);
                }
                s.Action=SurvivalAction.EatingMeal;
                s.MealsEatenToday++;
                s.LastMealMinute=minute;
                return;
            }
            int cohort=states[v].Residents.Length;
            for(int q=0;q<cohort;q++)
            {
                if(q!=p&&states[v].Residents[q].Alive&&CanTrade(v,p,q)&&Distance(s.X,s.Z,states[v].Residents[q].X,states[v].Residents[q].Z)<=rules.Social.ConversationMetres)
                {
                    if(TryTrade(v,p,q,minute))return;
                }
            }
            DecideSocial(v,p,minute);
        }

        void DecideEveningSocial(int v,int p,double minute)
        {
            var s=states[v].Residents[p];var a=social[v].Agents[p];
            if(s.IsPossessed||a.IsPossessed||s.IsUnconscious||s.Action==SurvivalAction.SquadControlled)return;
            CheckShelterProgression(v,p,minute);
            CheckCivicInfrastructureProgression(v,p,minute);
            var profile=villageProfiles[v][p];var place=habitats[v].Placements[p];
            double m=minute%1440.0;if(m<0)m+=1440.0;

            if(m>=1260.0)
            {
                double sx=place.ShelterX!=0?place.ShelterX:place.HomeX;
                double sz=place.ShelterZ!=0?place.ShelterZ:place.HomeZ;
                if(Distance(s.X,s.Z,sx,sz)>2.0)
                {
                    if(s.Action!=SurvivalAction.ToShelter||Distance(a.DestinationX,a.DestinationZ,sx,sz)>0.5)
                    {
                        SetSocialDestination(v,p,SurvivalAction.ToShelter,sx,sz,minute);
                    }
                    return;
                }
                else
                {
                    var effShelter=s.CurrentShelter!=ShelterKind.RoughGround?s.CurrentShelter:profile.AssignedShelter;
                    if(effShelter==ShelterKind.House)
                    {
                        if(s.Food>1.5&&s.HomeStoredFood<profile.StorageCapacity)
                        {
                            double store=Math.Min(s.Food-1.0,profile.StorageCapacity-s.HomeStoredFood);
                            s.Food-=store;s.HomeStoredFood+=store;
                        }
                        if(s.Water>1.5&&s.HomeStoredWater<profile.StorageCapacity)
                        {
                            double store=Math.Min(s.Water-1.0,profile.StorageCapacity-s.HomeStoredWater);
                            s.Water-=store;s.HomeStoredWater+=store;
                        }
                    }
                    s.Action=SurvivalAction.Idle;
                    navigation[v].Cancel(p);
                    AmbientIdleWander(v,p,minute);
                    return;
                }
            }
            DecideSocial(v,p,minute);
        }
    }
}
