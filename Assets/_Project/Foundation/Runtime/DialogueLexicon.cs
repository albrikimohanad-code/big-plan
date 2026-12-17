using System;
using UnityEngine;
namespace WorldFoundation
{
    [Serializable] public sealed class DialoguePattern
    {
        public SocialEventKind Kind;
        [TextArea] public string[] Clauses;
    }
    [CreateAssetMenu(menuName="World Foundation/Dialogue Lexicon")]
    public sealed class DialogueLexicon:ScriptableObject
    {
        [Tooltip("Clauses describe structured events. Tokens: {speaker}, {listener}, {subject}, {resource}, {place}, {confidence}, {origin}, {evidence}, {reason}, {quantity}, {age}.")]
        public DialoguePattern[] Patterns;
        public string[] EnviousRumourEndings={"I would be careful sharing discoveries with them.","Perhaps we should stop giving them our information."};
        public string[] Witnessed={"I saw it myself", "From what I witnessed"};
        public string[] Hearsay={"I heard about it", "Someone told me"};
        public string[] Inferred={"This is only a suspicion", "I cannot prove it"};
        static readonly System.Text.StringBuilder buffer=new System.Text.StringBuilder(256);
        static string NaturalBearing(ResourceSiteDefinition site)=>NaturalBearing(site,0,0);
        static string NaturalBearing(ResourceSiteDefinition site,double x,double z)
        {
            if(site!=null)
            {
                double sx=site.X,sz=site.Z;double sdist=Math.Sqrt(sx*sx+sz*sz);
                string sdir=sdist<8?"near the center":sz>8?(sx>8?"to the northeast":sx<-8?"to the northwest":"to the north"):sz<-8?(sx>8?"to the southeast":sx<-8?"to the southwest":"to the south"):(sx>8?"to the east":"to the west");
                string id=site.Id.Replace('_',' ');
                return $"{sdir} at the {id}";
            }
            double dist=Math.Sqrt(x*x+z*z);
            if(dist<8)return "near the village center";
            return z>8?(x>8?"out to the northeast":x<-8?"out to the northwest":"out to the north"):z<-8?(x>8?"out to the southeast":x<-8?"out to the southwest":"out to the south"):(x>8?"out to the east":"out to the west");
        }
        static string NaturalQuantity(double qty)
        {
            if(qty<=0.1)return "virtually dry";
            if(qty<2.0)return "dwindling";
            if(qty<6.0)return "moderate";
            return "plentiful";
        }
        static string NaturalAge(double minutes)
        {
            int m=(int)Math.Max(0,minutes);
            if(m<3)return "just now";
            if(m<60)return $"{m}m ago";
            int h=m/60;
            return h==1?"an hour ago":$"{h} hours ago";
        }
        static string WithholdingReason(SocialReason reason)
        {
            switch(reason)
            {
                case SocialReason.Secrecy: return "times are too perilous to share my caches with anyone";
                case SocialReason.Scarcity: return "supplies are too scarce to divide";
                case SocialReason.Distrust: return "I do not know you well enough to trust you with this";
                case SocialReason.Exhaustion: return "I am too exhausted to discuss this";
                default: return "I must keep this to myself for now";
            }
        }
        static string CorrectionReason(SocialReason reason)
        {
            switch(reason)
            {
                case SocialReason.Testimony: return "I verified your directions firsthand; you spoke the truth";
                case SocialReason.Compassion: return "your willingness to share proves my suspicions were mistaken";
                default: return "I have direct evidence now; I am correcting my assumptions";
            }
        }
        static string LaborBargainReason(SocialReason reason)
        {
            switch(reason)
            {
                case SocialReason.Exploitation: return "exploitative terms enforced: 'You will toil and sweat, taking only bare scraps (20%). The rest is mine!'";
                case SocialReason.Relief: return "charitable relief granted: immediate emergency provisions and mutual aid";
                default: return "fair partnership agreed: 'We will share the sweat and harvest equally' (50/50 equal harvest)";
            }
        }
        public string Compose(SocialEvent e,SurvivalSimulation sim,string village)
        {
            string name(int p)
            {
                if (p < 0) return "someone";
                var hab = sim.FindHabitat(village);
                if (hab != null && hab.Residents != null && p < hab.Residents.Length)
                {
                    string profId = hab.Residents[p].ProfileId;
                    int pIdx = sim.ProfileIndex(profId);
                    if (pIdx >= 0 && pIdx < sim.Profiles.Count)
                        return sim.Profiles[pIdx].DisplayName;
                }
                return (p >= 0 && p < sim.Profiles.Count) ? sim.Profiles[p].DisplayName : "someone";
            }
            string[] choices=e.Evidence==EvidenceKind.Witnessed?Witnessed:e.Evidence==EvidenceKind.Hearsay?Hearsay:Inferred;
            string Pick(string[] values)=>values!=null&&values.Length>0?values[(int)(e.Sequence%values.Length)]:"";
            var site=sim.ResourceDefinition(village,e.Resource);
            string place=NaturalBearing(site,e.X,e.Z);
            string resource=site==null?"supplies":site.Kind==ResourceKind.Water?"water":"food";
            string reasonText=e.Kind==SocialEventKind.Withheld?WithholdingReason(e.Reason):e.Kind==SocialEventKind.Corrected?CorrectionReason(e.Reason):e.Kind==SocialEventKind.LaborBargain?LaborBargainReason(e.Reason):e.Reason.ToString().ToLowerInvariant();
            string evidence=Pick(choices);
            string body;
            if(e.Kind==SocialEventKind.Rumour)
            {
                if(e.Confidence<40)
                    body="I have an uneasy suspicion that {subject} is hoarding supplies, though I cannot prove it.";
                else if(e.Confidence<75)
                    body="Someone saw {subject} slipping away with extra supplies; I believe they are keeping secrets from the village.";
                else
                    body="I confirmed it firsthand: {subject} is hoarding supplies while others struggle.";
                if(e.Reason==SocialReason.Envy)body+=" "+Pick(EnviousRumourEndings);
            }
            else if(e.Kind==SocialEventKind.Refused&&e.Reason==SocialReason.Scarcity)
            {
                string[] unknownClauses=new[]{
                    "I have not found any {resource} either; I am searching as well.",
                    "I do not know of any {resource} nearby; the wells and caches are dry."
                };
                body=Pick(unknownClauses);
            }
            else if(e.Kind==SocialEventKind.UnknownResource)
            {
                string[] unknownClauses=new[]{
                    "I have not found any {resource} either; I am searching as well.",
                    "I do not know where to find {resource}; our supplies are running low.",
                    "No {resource} sites found around here. We must keep looking."
                };
                body=Pick(unknownClauses);
            }
            else if(e.Kind==SocialEventKind.ShelterUpgraded)
            {
                string[] shelterClauses=new[]{
                    "Upgraded living quarters {place}: established a more resilient dwelling for survival.",
                    "Invested hard-earned coins to upgrade shelter {place}.",
                    "Improved shelter {place}, increasing comfort and insulation against harsh weather."
                };
                body=Pick(shelterClauses);
            }
            else
            {
                var pattern=Patterns==null?null:Array.Find(Patterns,p=>p!=null&&p.Kind==e.Kind);
                body=Pick(pattern?.Clauses);
                if(string.IsNullOrEmpty(body))body=e.Kind+" ("+reasonText+")";
            }

            lock(buffer)
            {
                buffer.Clear();
                int day=(int)(e.Minute/1440)+1,hour=((int)e.Minute%1440)/60,min=(int)e.Minute%60;
                buffer.Append(day).Append('/').Append(hour.ToString("00")).Append(':').Append(min.ToString("00")).Append(' ');
                if(e.Listener<0)
                {
                    buffer.Append("[Field Note] ").Append(name(e.Actor)).Append(": ");
                }
                else
                {
                    buffer.Append(name(e.Actor)).Append(" > ").Append(name(e.Listener)).Append(": ");
                }
                int len=body.Length;
                for(int i=0;i<len;i++)
                {
                    if(body[i]=='{'&&(i+2)<len)
                    {
                        int close=body.IndexOf('}',i+1);
                        if(close>i)
                        {
                            string token=body.Substring(i+1,close-i-1);
                            switch(token)
                            {
                                case "speaker": buffer.Append(name(e.Actor)); break;
                                case "listener": buffer.Append(name(e.Listener)); break;
                                case "subject": buffer.Append(name(e.Subject)); break;
                                case "resource": buffer.Append(resource); break;
                                case "place": buffer.Append(place); break;
                                case "confidence": buffer.Append(e.Confidence.ToString("0")).Append('%'); break;
                                case "origin": buffer.Append(name(e.Origin)); break;
                                case "evidence": buffer.Append(evidence); break;
                                case "reason": buffer.Append(reasonText); break;
                                case "quantity": buffer.Append(NaturalQuantity(e.ResourceQuantity)); break;
                                case "age": buffer.Append(NaturalAge(e.Minute-e.ObservationMinute)); break;
                                default: buffer.Append('{').Append(token).Append('}'); break;
                            }
                            i=close;
                            continue;
                        }
                    }
                    buffer.Append(body[i]);
                }
                return buffer.ToString();
            }
        }
        public void SetDefaults()
        {
            Patterns=new[]{
                P(SocialEventKind.Discovered,"Discovered a {resource} site {place}. {evidence}.","Located a {resource} site {place}."),
                P(SocialEventKind.Depleted,"The {resource} site {place} is exhausted. Must search elsewhere."),
                P(SocialEventKind.Asked,"Do you know where I could find any {resource}?","Have you seen any {resource} that could help me survive?"),
                P(SocialEventKind.UnknownResource,
                    "I have not found any {resource} either; I am searching as well.",
                    "I do not know where to find {resource}; our supplies are running low.",
                    "No {resource} sites found around here. We must keep looking."),
                P(SocialEventKind.Shared,"{evidence}: there is a {resource} site {place}. Stock was {quantity}, seen {age}.","Try heading {place} for {resource}. Reported {quantity} stock, seen {age}."),
                P(SocialEventKind.Withheld,"I will not share that information; {reason}.","I am keeping my discoveries to myself; {reason}."),
                P(SocialEventKind.Inferred,"{subject} looks surprisingly healthy. Perhaps they found supplies, though I do not know where."),
                P(SocialEventKind.Rumour,"I suspect {subject} is withholding supplies from the village."),
                P(SocialEventKind.Corrected,"{reason}."),
                P(SocialEventKind.Agreed,"Let us search different sectors and meet back here. Return sooner if you find supplies."),
                P(SocialEventKind.Returned,"I came back as agreed. Let us exchange what we learned."),
                P(SocialEventKind.MissedMeeting,"My partner did not meet before the deadline. I must press on."),
                P(SocialEventKind.SharedSupplies,"I know trust has been thin between us. Please, take some of my supplies as a gesture of goodwill.","Take some of my supplies. You need them more than I do."),
                P(SocialEventKind.Refused,"I do not trust you enough to talk right now.","Leave me be; I will fend for myself."),
                P(SocialEventKind.Searching,"I will search another part of the village."),
                P(SocialEventKind.CorpseSighted,
                    "Found the remains of {subject} {place}. The elements have claimed another life.",
                    "Stumbled upon {subject}'s body {place}. A grim reminder of how fragile we are."),
                P(SocialEventKind.Looted,
                    "Scavenged surviving rations from {subject}'s pack {place}. A bitter necessity to endure another day.",
                    "Searched {subject}'s remains {place} and secured usable provisions. We cannot let supplies go to waste.",
                    "Recovered remaining supplies from {subject}'s body {place}. May their memory forgive what hunger demands."),
                P(SocialEventKind.Buried,
                    "Salvaged remaining provisions for the village and laid {subject} to rest {place}. Rest peacefully, friend.",
                    "Laid {subject} to rest {place} beneath stones and earth. Their remaining supplies have been preserved for the living.",
                    "Gave {subject} an honorable burial {place}. No one in this village should lie unremembered under the open sky."),
                P(SocialEventKind.WorkedTogether,
                    "Worked alongside {listener} at the {resource} site {place}. Cooperative labor yielded {quantity} provisions for our community.",
                    "Joined {listener} in extracting {resource} {place}. Together our efforts produced {quantity} supplies.",
                    "Teamed up with {listener} to labor at the {resource} site {place}: 'Many hands make light work' — united labor extracted {quantity} {resource}."),
                P(SocialEventKind.Threatened,
                    "Confronted {listener} at the {resource} site {place}: 'Stay back! This site is claimed under my watch!'",
                    "Warned {listener} away from the {resource} site {place}: 'Back away! I will defend these supplies if I must!'",
                    "Threatened {listener} at the {resource} site {place}: 'Back away! This resource is in my custody!' They yielded and dispersed outward."),
                P(SocialEventKind.Traded,
                    "Completed a barter exchange with {listener} {place}: traded provisions based on fair local scarcity.",
                    "Negotiated a commodity swap with {listener} {place}. Balanced survival needs through mutual commerce.",
                    "Traded supplies with {listener} {place}. Mutual barter preserved both our lives without conflict."),
                P(SocialEventKind.LaborBargain,
                    "Formed a labor bargain with {listener} at the {resource} site {place}: {reason}.",
                    "Negotiated emergency labor terms with {listener} at {place}: {reason}."),
                P(SocialEventKind.CharityFormed,
                    "Formed a charitable relief committee with {listener} at the {resource} site {place}: 'None shall starve among us!' Emergency relief provided to the needy.",
                    "Established a humanitarian mutual aid pact with {listener} at {place}. Surplus supplies dedicated to communal care."),
                P(SocialEventKind.WarehouseBuilt,
                    "Villagers and philanthropists constructed a communal warehouse {place}! Public storehouse opened for village security.",
                    "Completed construction of the village communal warehouse {place}: 'Cooperation is the foundation of survival' — a safe haven for communal grain and water.",
                    "A public warehouse has been erected {place} through generous donations. Supplies will now be safeguarded for the needy."),
                P(SocialEventKind.WarehouseRevolt,
                    "Desperate villagers stormed the warehouse {place}: 'الجوع كافر' (famine knows no master)! The populace seized hoarded supplies from {subject} and distributed to the hungry.",
                    "A popular revolt broke out at the village warehouse {place}: 'الجوع كافر'! Corrupt keeper deposed and storehouse unlocked for the people.",
                    "Famine drove the village to revolt at {place}: 'الجوع كافر'. Hoarded stores breached and distributed under communal decree."),
                P(SocialEventKind.ExploitationRebellion,
                    "{speaker} revolted against {listener}'s oppressive terms at {place}: 'طفح الكيل!' (Enough is enough!) Contract shattered and labor reclaimed.",
                    "{speaker} declared a strike against {listener} {place}: 'لا استعباد بعد اليوم!' (No more servitude!) Exploitative servitude has ended.",
                    "{speaker} rebelled against coercive exploitation by {listener} {place}: 'طفح الكيل!' Reclaiming freedom and control over their labor."),
                P(SocialEventKind.MigrationDeparted,
                    "{speaker} packed their belongings and migrated away from the village: 'لا مقام لنا في أرض الجوع والبرد' (No staying in a land of hunger and frost). Departed toward neighboring lands.",
                    "{speaker} abandoned their shelter due to unbearable conditions: 'لا مقام لنا في أرض الجوع والبرد', setting out along the road network to seek refuge elsewhere.",
                    "{speaker} departed from the village: 'لا مقام لنا في أرض الجوع والبرد' — chronic desperation forced them onto the road network in search of hospitable shelter."),
                P(SocialEventKind.SecretLeaked,
                    "{speaker} spitefully leaked {subject}'s secret {resource} cache {place} to rivals: 'خيانة بخيانة والبادئ أظلم' (treachery for treachery, and the instigator is to blame).",
                    "{speaker} revealed the hidden location of {subject}'s private reserves {place} out of bitter resentment: 'خيانة بخيانة والبادئ أظلم'.",
                    "{speaker} exposed {subject}'s hoarded caches to the community {place}: 'خيانة بخيانة والبادئ أظلم', shattering their monopoly on survival."),
                P(SocialEventKind.ShelterUpgraded,
                    "{speaker} upgraded their shelter {place}: established a more resilient dwelling for survival.",
                    "{speaker} invested hard-earned coins to upgrade their shelter {place}.",
                    "{speaker} improved their living quarters {place}, increasing comfort and insulation against harsh weather."),
                P(SocialEventKind.FactionFormed,
                    "{speaker} and their comrades established a new faction {place}: 'United we stand!' A colored territorial perimeter has been claimed.",
                    "A new faction has been declared by {speaker} {place}! Turf marked and group banner hoisted for all to see.",
                    "{speaker} united their faction {place}, marking distinct colored territorial borders across the district."),
                P(SocialEventKind.TerritoryClaimed,
                    "{speaker}'s faction fortified their territory {place}: 'This ground is under our collective protection!'",
                    "Expanded territorial turf {place} under the faction's banner. Borders reinforced against trespassers."),
                P(SocialEventKind.TributeDemanded,
                    "Enforcers confronted {listener} {place}: 'Pay protection tribute to our syndicate, or suffer the consequences!'",
                    "Syndicate guards demanded turf tax from {listener} {place}: 'Your home sits on our turf — tribute is mandatory!'"),
                P(SocialEventKind.TributePaid,
                    "{speaker} paid tribute {place} to ensure safety inside the syndicate's territory.",
                    "{speaker} delivered required supplies {place} to the gang's stash to buy peace on their turf."),
                P(SocialEventKind.TerritoryEnforced,
                    "{speaker}'s faction asserted authority over non-members residing within their borders {place}.",
                    "Territorial laws enforced {place}: residents inside the perimeter must abide by faction decree.")};
        }
        static DialoguePattern P(SocialEventKind kind,params string[] clauses)=>new DialoguePattern{Kind=kind,Clauses=clauses};
    }
}
