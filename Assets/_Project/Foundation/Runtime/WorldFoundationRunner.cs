using UnityEngine;
namespace WorldFoundation
{
    [DefaultExecutionOrder(-1000)]
    public sealed class WorldFoundationRunner:MonoBehaviour
    {
        public WorldDefinition Definition;
        public SurvivalExperiment Experiment;
        public SurvivalSimulation Survival {get;private set;}
        [Range(0,100)] public float Speed=1;
        [Tooltip("Maximum simulated minutes advanced in one rendered frame. Prevents a slow frame feeding an ever larger catch-up. Every accepted game tick still runs; requested speed is limited by available CPU.")]
        [Range(.016667f,2)] public float MaxGameMinutesPerFrame=.1f;
        [Range(10,1200)] public int MaxSurvivalTicksPerFrame=60;
        [Tooltip("CPU budget for simulation per rendered frame. A single deterministic tick is indivisible.")]
        [Range(1,20)] public float SimulationBudgetMilliseconds=6;
        [Tooltip("Maximum lead of the world clock over the slowest village, in fixed ticks. Prevents loading-time catch-up debt.")]
        [Range(1,10)] public int MaxVillageLagTicks=2;
        public bool TransitionInProgress {get;internal set;}
        public bool Paused {get;set;}
        public bool EnableStoryQuests = false;
        [Header("Scale Benchmark")]
        public bool Enable500Benchmark = false;
        public double EffectiveSpeed {get;private set;}
        double rateSeconds,rateMinutes,tickCostMilliseconds;
        [Header("Simulation LOD (game minutes, distance in kilometres)")]
        [Min(0)] public float NearbyRadiusKm=18;
        [Min(1)] public float NearbyIntervalMinutes=15;
        [Min(1)] public float DistantIntervalMinutes=60;
        public WorldClockClimate World {get;private set;}
        public string Error {get;private set;}
        public long HoursObserved {get;private set;}
        public long DaysObserved {get;private set;}
        public long WeatherChangesObserved {get;private set;}
        void Awake()
        {
            if (Definition != null && Definition.Settings != null)
            {
                Initialize(Definition, Experiment);
            }
        }
        public void Initialize(WorldDefinition def, SurvivalExperiment exp)
        {
            if (def != null) Definition = def;
            if (exp != null) Experiment = exp;
            if (World == null && Definition != null && Definition.Settings != null)
            {
                try
                {
                    World = new WorldClockClimate(Definition.Settings);
                    if (Experiment != null)
                    {
                        Survival = Experiment.Create(World);
                        if (Survival != null)
                        {
                            if (EnableStoryQuests && Survival.QuestCount == 0) Survival.InitializeDefaultQuests();
                            if (Survival.Squad == null || Survival.Squad.MemberCount == 0) Survival.InitializeDefaultSquad("v01_p01");
                        }
                    }
                    World.HourPassed += OnHour; World.DayPassed += OnDay; World.WeatherChanged += OnWeather;
                    enabled = true;
                    Error = null;
                }
                catch (System.Exception e) { Error = e.Message; Debug.LogError("World Foundation: " + Error, this); enabled = false; }
            }
        }
        void OnHour(long hour){HoursObserved++;}void OnDay(long day){DaysObserved++;}void OnWeather(WeatherChange change){WeatherChangesObserved++;}
        void Start()
        {
            if (GetComponent<FactionTerritoryView>() == null)
            {
                gameObject.AddComponent<FactionTerritoryView>();
            }
            VillageEnvironment.EnsureCanvasAndEventSystem();
        }
        void Update()
        {
            if(World==null)return;
            if(Paused){rateSeconds=rateMinutes=0;return;}
            double radius=Mathf.Max(0,NearbyRadiusKm);if(World.NearbyRadiusKm!=radius){World.NearbyRadiusKm=radius;World.SelectVillage(World.SelectedVillage);}World.NearbyIntervalMinutes=Mathf.Max(1,NearbyIntervalMinutes);World.DistantIntervalMinutes=System.Math.Max(World.NearbyIntervalMinutes,DistantIntervalMinutes);
            double elapsed=Time.deltaTime,minutesPerSecond=Definition.Settings.GameMinutesPerSecond;
            double admitted=Speed>0&&minutesPerSecond>0?System.Math.Min(elapsed,Mathf.Max(1f/60,MaxGameMinutesPerFrame)/(Speed*minutesPerSecond)):elapsed;
            double before=World.Minutes;
            if(TransitionInProgress)admitted=0;
            if(Survival!=null&&Speed>0&&minutesPerSecond>0)
            {
                double available=System.Math.Max(0,Survival.OldestCompletedMinute+Mathf.Max(1,MaxVillageLagTicks)*Survival.StepMinutes-World.Minutes);
                admitted=System.Math.Min(admitted,available/(Speed*minutesPerSecond));
                // Admit fractional time at the measured processing rate, instead of advancing
                // a whole tick in a burst whenever the slowest village catches up.
                if(tickCostMilliseconds>0)
                {
                    double capacity=Mathf.Max(1,SimulationBudgetMilliseconds)/tickCostMilliseconds;
                    capacity=System.Math.Min(capacity,Mathf.Max(10,MaxSurvivalTicksPerFrame));
                    double frameMinutes=capacity*Survival.StepMinutes/Survival.Habitats.Count*.85;
                    admitted=System.Math.Min(admitted,frameMinutes/(Speed*minutesPerSecond));
                }
            }
            World.Advance(admitted,Speed);
            Survival?.UpdateRealtime(Mathf.Max(10,MaxSurvivalTicksPerFrame),Mathf.Max(1,SimulationBudgetMilliseconds));
            if(Survival!=null&&Survival.LastRealtimeTicks>0)
            {
                double cost=Survival.LastRealtimeMilliseconds/Survival.LastRealtimeTicks;
                // React quickly when a burst/JIT cost has passed; otherwise a single slow
                // first tick could throttle the clock for minutes after startup.
                double weight=cost<tickCostMilliseconds?.5:.2;
                tickCostMilliseconds=tickCostMilliseconds<=0?cost:tickCostMilliseconds*(1-weight)+cost*weight;
            }
            rateSeconds+=elapsed;rateMinutes+=World.Minutes-before;if(rateSeconds>=1){EffectiveSpeed=rateMinutes/(rateSeconds*minutesPerSecond);rateSeconds=rateMinutes=0;}
        }
    }
}



