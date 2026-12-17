using UnityEngine;
namespace WorldFoundation
{
    // Authored scene objects are views of persistent state, never owners of physiology.
    public sealed class SurvivorView:MonoBehaviour
    {
        public SurvivorProfile Profile;
        public VillageSceneDefinition Village;
        [Header("Authoring positions: bake after moving these in the Hierarchy")]
        public Transform Home, WaterAccess, FoodAccess;
        public Transform Body;
        public Renderer BodyRenderer;
        public TextMesh Label;
        public int ResidentSlot = -1;
        public static SurvivorView PossessedAvatar { get; private set; }
        public bool IsPossessed => state != null && state.IsPossessed;
        public static readonly System.Collections.Generic.List<SurvivorView> AllViews = new System.Collections.Generic.List<SurvivorView>();
        public static bool HasActiveInteractionPrompt { get; set; }
        public static SurvivorView ActiveInteractionTarget { get; set; }
        public static int ActiveInteractionTargetSlot { get; set; } = -1;
        public static SurvivorState ActiveInteractionTargetState { get; set; }
        public static string ActiveInteractionTargetName { get; set; }
        public static string ActiveInteractionPromptText { get; set; }
        public const string ProtagonistProfileId = "v01_p01";

        void OnEnable()
        {
            if (!AllViews.Contains(this)) AllViews.Add(this);
        }

        void OnDisable()
        {
            AllViews.Remove(this);
            if (PossessedAvatar == this) Unpossess();
        }

        public static bool PossessAvatar(string profileId)
        {
            if (string.IsNullOrEmpty(profileId)) return false;
            for (int i = 0; i < AllViews.Count; i++)
            {
                var v = AllViews[i];
                if (v != null && v.Profile?.Traits != null && v.Profile.Traits.Id == profileId)
                {
                    v.Possess();
                    return true;
                }
            }
            return false;
        }

        public void Possess()
        {
            if (state == null || !state.Alive || state.Health <= 0) return;
            if (PossessedAvatar != null && PossessedAvatar != this) PossessedAvatar.Unpossess();
            PossessedAvatar = this;
            if (boundSimulation != null && Village != null && Profile?.Traits != null)
            {
                boundSimulation.SetPossessed(Village.VillageId, Profile.Traits.Id, true);
            }
            else if (state != null)
            {
                state.IsPossessed = true;
            }
            var cam = Object.FindAnyObjectByType<VillageCamera>();
            if (cam != null) cam.SetTrackingTarget(transform);
        }

        public void Unpossess()
        {
            HasActiveInteractionPrompt = false;
            ActiveInteractionTarget = null;
            ActiveInteractionTargetSlot = -1;
            ActiveInteractionTargetState = null;
            ActiveInteractionTargetName = null;
            ActiveInteractionPromptText = null;
            if (PossessedAvatar == this) PossessedAvatar = null;
            if (boundSimulation != null && Village != null && Profile?.Traits != null)
            {
                boundSimulation.SetPossessed(Village.VillageId, Profile.Traits.Id, false);
            }
            else if (state != null)
            {
                state.IsPossessed = false;
            }
            if (state != null && trail != null)
            {
                trail.Clear();
                trail.Add(runner != null && runner.World != null ? runner.World.Minutes : 0, state.X, state.Y, state.Z);
            }
            var cam = Object.FindAnyObjectByType<VillageCamera>();
            if (cam != null && cam.TrackingTarget == transform) cam.SetTrackingTarget(null);
        }
        WorldFoundationRunner runner;SurvivorState state;int profileIndex=-1;float nextLabel;MaterialPropertyBlock block;Camera mainCam;HabitatState habitat;
        Color cachedColor; bool hasCachedColor; Quaternion cachedCamRot;
        readonly MotionTrail trail=new MotionTrail();SurvivalSimulation boundSimulation;

        void OnDestroy()
        {
            if (PossessedAvatar == this) Unpossess();
            if(boundSimulation!=null)boundSimulation.MotionSampled-=OnMotion;
        }
        void OnMotion(string village,int profile,double minute,double x,double y,double z)
        {if(Village!=null&&village==Village.VillageId&&profile==(ResidentSlot>=0?ResidentSlot:profileIndex))trail.Add(minute,x,y,z);}
        public SurvivorState State=>state;
        void Start()
        {
            runner=Object.FindAnyObjectByType<WorldFoundationRunner>();
            block=new MaterialPropertyBlock();
            mainCam=Camera.main;
            EnsureCollider();
            EnsureVisionCone();
        }

        void EnsureVisionCone()
        {
            if (Profile?.Traits == null) return;
            if (state != null && state.IsPossessed)
            {
                var existing = GetComponentInChildren<VisionConeView>();
                if (existing != null) Destroy(existing.gameObject);
                return;
            }

            var cone = GetComponentInChildren<VisionConeView>();
            if (cone == null)
            {
                var coneGo = new GameObject("VisionCone", typeof(VisionConeView));
                coneGo.transform.SetParent(transform, false);
                coneGo.transform.localPosition = new Vector3(0, 0.1f, 0);
                coneGo.transform.localRotation = Quaternion.identity;
                var cv = coneGo.GetComponent<VisionConeView>();
                cv.BoundSurvivor = this;
            }
        }
        void EnsureCollider()
        {
            var col=GetComponent<Collider>();
            if(col==null)
            {
                var cap=gameObject.AddComponent<CapsuleCollider>();
                cap.center=new Vector3(0,1f,0);
                cap.height=2f;
                cap.radius=0.5f;
                cap.isTrigger=true;
            }
        }
        void Update()
        {
            if(runner?.Survival==null||Profile==null||Village==null)return;
            if(boundSimulation!=runner.Survival)
            {
                if(boundSimulation!=null)boundSimulation.MotionSampled-=OnMotion;
                boundSimulation=runner.Survival;boundSimulation.MotionSampled+=OnMotion;
                profileIndex=-1;habitat=null;state=null;trail.Clear();
            }
            habitat=boundSimulation.FindHabitat(Village.VillageId);
            if(habitat==null||habitat.Residents==null)return;

            if(ResidentSlot<0||ResidentSlot>=habitat.Residents.Length)
            {
                ResidentSlot=boundSimulation.ResidentIndex(Village.VillageId, Profile.Traits.Id);
                if(ResidentSlot<0)return;
            }
            profileIndex=ResidentSlot;
            var current=habitat.Residents[ResidentSlot];
            EnsureVisionCone();
            if (current != null && current.ProfileId != Profile.Traits.Id)
            {
                var newProf = runner?.Experiment?.Profiles != null ? System.Array.Find(runner.Experiment.Profiles, p => p != null && p.Traits != null && p.Traits.Id == current.ProfileId) : null;
                if (newProf != null)
                {
                    Profile = newProf;
                    gameObject.name = $"Survivor_{Profile.Traits.Id}";
                    if (Label != null) Label.text = Profile.Traits.DisplayName;
                    hasCachedColor = false;
                    trail.Clear();
                }
            }
            if(!ReferenceEquals(state,current)){state=current;trail.Clear();trail.Add(boundSimulation.StartMinutes+habitat.CompletedTicks*boundSimulation.StepMinutes,state.X,state.Y,state.Z);}

            if (state != null && state.Departed)
            {
                if (Body != null && Body.gameObject.activeSelf) Body.gameObject.SetActive(false);
                if (Label != null && Label.gameObject.activeSelf) Label.gameObject.SetActive(false);
                var col = GetComponent<Collider>();
                if (col != null && col.enabled) col.enabled = false;
                return;
            }
            else
            {
                if (Body != null && !Body.gameObject.activeSelf) Body.gameObject.SetActive(true);
                if (Label != null && !Label.gameObject.activeSelf) Label.gameObject.SetActive(true);
            }

            if (state.IsPossessed)
            {
                HandlePossessedInput();
                transform.position = new Vector3((float)state.X, (float)state.Y, (float)state.Z);
            }
            else if (state.Action == SurvivalAction.SquadControlled && PossessedAvatar != null && PossessedAvatar != this && PossessedAvatar.state != null && PossessedAvatar.state.Alive)
            {
                // Companion Follow Formation
                var leader = PossessedAvatar;
                if (state.Posture != leader.state.Posture)
                {
                    state.Posture = leader.state.Posture;
                }

                Vector3 forward = leader.transform.forward;
                Vector3 right = leader.transform.right;

                // Staggered formation offsets: Slot 1: (-1.0, -1.2), Slot 2: (+1.0, -1.2), Slot 3: (0.0, -2.2)
                int slot = ResidentSlot >= 0 ? ResidentSlot : 1;
                Vector2 off = slot % 3 == 1 ? new Vector2(-1.0f, -1.2f) : (slot % 3 == 2 ? new Vector2(1.0f, -1.2f) : new Vector2(0.0f, -2.2f));
                Vector3 targetPos = leader.transform.position + right * off.x + forward * off.y;

                float distSq = (transform.position - targetPos).sqrMagnitude;
                if (distSq > 0.04f)
                {
                    transform.position = Vector3.Lerp(transform.position, targetPos, 8f * Time.deltaTime);
                    Vector3 lookDir = targetPos - transform.position;
                    lookDir.y = 0;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), 1f - Mathf.Exp(-12f * Time.deltaTime));
                    }
                }
            }
            else
            {
                double displayMinute=runner.World.Minutes-(Mathf.Max(1,runner.MaxVillageLagTicks)+1)*boundSimulation.StepMinutes;
                if(trail.Sample(displayMinute,out double x,out double y,out double z))
                {
                    Vector3 position=new Vector3((float)x,(float)y,(float)z);
                    Vector3 direction=position-transform.position;direction.y=0;
                    float dist = direction.magnitude;
                    if (dist > 100f || transform.position == Vector3.zero)
                    {
                        transform.position = position;
                    }
                    else
                    {
                        transform.position = Vector3.Lerp(transform.position, position, 15f * Time.deltaTime);
                    }
                    if(direction.sqrMagnitude>.0001f&&state.Alive&&state.Action!=SurvivalAction.Sleeping)
                        transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(direction),1f-Mathf.Exp(-12f*Time.deltaTime));
                }
            }

            if(Body!=null)
            {
                if(!state.Alive)
                {
                    Body.localScale=Vector3.one;
                    Body.localRotation=Quaternion.Euler(0,0,90);
                    Body.localPosition=state.Buried?new Vector3(0,.05f,0):new Vector3(0,.35f,0);
                    if (state.Buried)
                    {
                        var col = GetComponent<Collider>();
                        if (col != null && col.enabled) col.enabled = false;
                    }
                }
                else
                {
                    var col = GetComponent<Collider>();
                    if (col != null && !col.enabled) col.enabled = true;

                    if(state.Action==SurvivalAction.Sleeping || state.IsUnconscious)
                    {
                        Body.localScale=Vector3.one;
                        Body.localRotation=Quaternion.Euler(0,0,90);
                        Body.localPosition=new Vector3(0,.25f,0);
                    }
                    else
                    {
                        Body.localRotation=Quaternion.identity;
                        if (state.Posture == TacticalPosture.Crouch)
                        {
                            Body.localScale = new Vector3(1f, 0.6f, 1f);
                            Body.localPosition = new Vector3(0, 0.6f, 0);
                        }
                        else if (state.Posture == TacticalPosture.Prone)
                        {
                            Body.localScale = new Vector3(1f, 0.3f, 1f);
                            Body.localPosition = new Vector3(0, 0.3f, 0);
                        }
                        else
                        {
                            Body.localScale = Vector3.one;
                            Body.localPosition = new Vector3(0, 1f, 0);
                        }
                    }
                }
            }
            if(BodyRenderer!=null)
            {
                Color tint=Profile.Colour;
                if(Profile.EquippedClothing!=null&&Profile.EquippedClothing.ClothingTint.a>0.05f)
                {
                    tint=Color.Lerp(Profile.Colour,Profile.EquippedClothing.ClothingTint,0.4f);
                }
                Color targetColor=state.Alive?tint:(state.Buried?new Color(.25f,.28f,.3f):new Color(.6f,.15f,.15f));
                if(!hasCachedColor||cachedColor!=targetColor)
                {
                    block.SetColor("_BaseColor",targetColor);
                    BodyRenderer.SetPropertyBlock(block);
                    cachedColor=targetColor;
                    hasCachedColor=true;
                }
            }
            if(Label!=null)
            {
                if(mainCam==null)mainCam=Camera.main;
                bool isCloseEnough = true;
                if(mainCam!=null)
                {
                    // Distance LOD: If camera is farther than 35m, hide label and skip string interpolation
                    float sqrDist = (transform.position - mainCam.transform.position).sqrMagnitude;
                    isCloseEnough = sqrDist <= 1225.0f; // 35m squared
                    if (!isCloseEnough)
                    {
                        if (Label.gameObject.activeSelf) Label.gameObject.SetActive(false);
                    }
                    else
                    {
                        if (!Label.gameObject.activeSelf) Label.gameObject.SetActive(true);
                        Quaternion camRot=mainCam.transform.rotation;
                        if(cachedCamRot!=camRot)
                        {
                            Label.transform.rotation=camRot;
                            cachedCamRot=camRot;
                        }
                    }
                }
                if(isCloseEnough && Time.unscaledTime>=nextLabel)
                {
                    nextLabel=Time.unscaledTime+.5f;
                    string act=(state.NavigationStatus==NavigationStatus.Idle?state.Action.ToString():state.NavigationStatus.ToString());
                    if(state.Alive)
                    {
                        var social=runner?.Survival?.SocialState(Village.VillageId);
                        var a=(social!=null&&profileIndex>=0&&profileIndex<social.Agents.Length)?social.Agents[profileIndex]:null;
                        var contract=a!=null?a.ContractKind:LaborContractKind.None;

                        string factionTag = "";
                        if (a != null && a.FactionId > 0 && runner?.Survival != null)
                        {
                            if (runner.Survival.TryGetFaction(Village.VillageId, a.FactionId, out var fac))
                            {
                                string fKind = fac.Kind == FactionKind.Commune ? "[COMMUNE]" : fac.Kind == FactionKind.MerchantGuild ? "[GUILD]" : fac.Kind == FactionKind.SyndicateGang ? "[GANG]" : fac.Kind == FactionKind.DefenseLeague ? "[WATCH]" : fac.Kind == FactionKind.RebelParty ? "[REBEL]" : "[CLAN]";
                                factionTag = $" {fKind}";
                            }
                        }
                        string displayName = Profile.Traits.DisplayName + factionTag;

                        if (state.IsUnconscious)
                        {
                            Label.color = new Color(0.95f, 0.6f, 0.2f);
                            Label.text = $"{displayName}\n[KNOCKED OUT: {state.UnconsciousTimer:0.0}s]\nHP {state.Health:0}";
                        }
                        else if (state.IsPossessed)
                        {
                            string postureStr = state.Posture == TacticalPosture.Crouch ? " [CROUCH]" : (state.Posture == TacticalPosture.Prone ? " [PRONE]" : "");
                            Label.color = new Color(0.2f, 1f, 0.85f);
                            Label.text = $"{displayName}\n[POSSESSED{postureStr}]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Revolting)
                        {
                            Label.color=new Color(1f,.2f,.2f);
                            Label.text=$"{displayName}\n[REVOLTING]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Migrating||(a!=null&&a.Migrating))
                        {
                            Label.color=new Color(.85f,.45f,1f);
                            Label.text=$"{displayName}\n[MIGRATING]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(habitat!=null&&habitat.WarehouseKeeper==profileIndex)
                        {
                            Label.color=new Color(.95f,.75f,.25f);
                            string kLabel=habitat.WarehouseLocked?"[HOARDER]":"[KEEPER]";
                            Label.text=$"{displayName}\n{kLabel}\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Sleeping)
                        {
                            string sh=state.CurrentShelter==ShelterKind.House?"House":state.CurrentShelter==ShelterKind.Camp?"Camp":state.CurrentShelter==ShelterKind.Bedroll?"Bedroll":"Rough";
                            Label.color=new Color(.45f,.65f,1f);
                            Label.text=$"{displayName}\n[SLEEPING ({sh})]\nHP {state.Health:0} | Fat {state.Fatigue:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Patrolling||(Profile.Traits.IsNightGuard&&state.Action!=SurvivalAction.Sleeping))
                        {
                            Label.color=new Color(1f,.85f,.2f);
                            Label.text=$"{displayName}\n[NIGHT GUARD]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Trading||state.Action==SurvivalAction.ToMarket)
                        {
                            Label.color=new Color(.95f,.7f,.2f);
                            Label.text=$"{displayName}\n[MARKET]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.EatingMeal)
                        {
                            Label.color=new Color(1f,.6f,.2f);
                            Label.text=$"{displayName}\n[MEAL]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(contract==LaborContractKind.WageLabor)
                        {
                            Label.color=new Color(.95f,.85f,.25f);
                            Label.text=$"{displayName}\n[WAGE LABORER]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(contract==LaborContractKind.ExploitedLabor)
                        {
                            if(a!=null&&a.BetrayalReadiness>=50)
                            {
                                Label.color=new Color(1f,.35f,.15f);
                                Label.text=$"{displayName}\n[EXPLOITED - TENSION: {a.BetrayalReadiness:0}%]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                            }
                            else
                            {
                                Label.color=new Color(1f,.55f,.15f);
                                Label.text=$"{displayName}\n[EXPLOITED LABOR]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                            }
                        }
                        else if(contract==LaborContractKind.FairCooperation)
                        {
                            Label.color=new Color(.3f,.85f,1f);
                            Label.text=$"{displayName}\n[CO-OP PARTNER]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(contract==LaborContractKind.CharitableRelief)
                        {
                            Label.color=new Color(.95f,.45f,.95f);
                            Label.text=$"{displayName}\n[CHARITY RELIEF]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else if(state.Action==SurvivalAction.Working)
                        {
                            Label.color=new Color(.25f,1f,.45f);
                            Label.text=$"{displayName}\n[WORKING]\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C";
                        }
                        else
                        {
                            string despStr=a!=null&&a.Desperation>=60?$"\n[DESPERATE: {a.Desperation:0}%]":"";
                            Label.color=Color.white;
                            Label.text=$"{displayName}\nHP {state.Health:0}\n{state.BodyTemperature:0.0} C\n{act}{despStr}";
                        }
                    }
                    else
                    {
                        Label.color=state.Buried?new Color(.65f,.7f,.75f):new Color(1f,.25f,.25f);
                        Label.text=state.Buried?$"{Profile.Traits.DisplayName}\n[BURIED]":$"{Profile.Traits.DisplayName}\n[DEAD - UNBURIED]";
                    }
                }
            }
        }

        void HandlePossessedInput()
        {
            if (!state.Alive || state.Health <= 0)
            {
                Unpossess();
                return;
            }

            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null)
            {
                if (k.escapeKey.wasPressedThisFrame)
                {
                    Unpossess();
                    return;
                }

                // Posture toggles: [C] for Crouch, [X] for Prone, [Space] to stand back up
                if (k.cKey.wasPressedThisFrame)
                {
                    var nextPosture = state.Posture == TacticalPosture.Crouch ? TacticalPosture.Stand : TacticalPosture.Crouch;
                    if (boundSimulation != null && Village != null && Profile?.Traits != null)
                        boundSimulation.SetPosture(Village.VillageId, Profile.Traits.Id, nextPosture);
                    else
                        state.Posture = nextPosture;
                }
                else if (k.xKey.wasPressedThisFrame)
                {
                    var nextPosture = state.Posture == TacticalPosture.Prone ? TacticalPosture.Stand : TacticalPosture.Prone;
                    if (boundSimulation != null && Village != null && Profile?.Traits != null)
                        boundSimulation.SetPosture(Village.VillageId, Profile.Traits.Id, nextPosture);
                    else
                        state.Posture = nextPosture;
                }
                else if (k.spaceKey.wasPressedThisFrame && state.Posture != TacticalPosture.Stand)
                {
                    if (boundSimulation != null && Village != null && Profile?.Traits != null)
                        boundSimulation.SetPosture(Village.VillageId, Profile.Traits.Id, TacticalPosture.Stand);
                    else
                        state.Posture = TacticalPosture.Stand;
                }
            }

            Vector2 move = Vector2.zero;
            if (k != null)
            {
                move.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                move.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
            }

            // Universal Tactical Sprint on holding Left or Right Shift
            bool isSprinting = k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed) && move.sqrMagnitude > 0.001f && state.Stamina > 5.0 && state.Posture == TacticalPosture.Stand;

            if (isSprinting)
            {
                state.Stamina = System.Math.Max(0.0, state.Stamina - 16.0 * Time.deltaTime);
                if (boundSimulation != null && Village != null)
                {
                    boundSimulation.EmitNoise(Village.VillageId, state.X, state.Z, 9.0, ResidentSlot);
                }
            }
            else if (state.Stamina < 100.0)
            {
                state.Stamina = System.Math.Min(100.0, state.Stamina + 12.0 * Time.deltaTime);
            }

            if (move.sqrMagnitude > 0.001f)
            {
                move = Vector2.ClampMagnitude(move, 1f);
                if (mainCam == null) mainCam = Camera.main;
                Vector3 camFwd = mainCam != null ? Vector3.ProjectOnPlane(mainCam.transform.forward, Vector3.up).normalized : Vector3.forward;
                Vector3 camRight = mainCam != null ? Vector3.ProjectOnPlane(mainCam.transform.right, Vector3.up).normalized : Vector3.right;
                Vector3 moveDir = (camRight * move.x + camFwd * move.y).normalized;

                // Responsive locomotion speed: 4.8 m/s walk / 8.2 m/s sprint / 2.8 m/s crouch / 1.4 m/s prone
                float baseSpeed = isSprinting ? 8.2f : 4.8f;
                float speedFactor = state.Posture == TacticalPosture.Crouch ? (2.8f / 4.8f) : (state.Posture == TacticalPosture.Prone ? (1.4f / 4.8f) : 1.0f);
                float speed = baseSpeed * speedFactor;

                Vector3 delta = moveDir * (speed * Time.deltaTime);
                double targetX = state.X + delta.x;
                double targetZ = state.Z + delta.z;

                bool moved = false;
                if (boundSimulation != null && Village != null && Profile?.Traits != null)
                {
                    moved = boundSimulation.MovePossessedAvatar(Village.VillageId, Profile.Traits.Id, targetX, targetZ);
                }
                else
                {
                    state.X = targetX;
                    state.Z = targetZ;
                    moved = true;
                }

                if (moved && moveDir.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), 1f - Mathf.Exp(-15f * Time.unscaledDeltaTime));
                }
            }

            CheckProximityInteractions();
        }

        void CheckProximityInteractions()
        {
            if (state == null || !state.Alive || habitat?.Residents == null)
            {
                HasActiveInteractionPrompt = false;
                ActiveInteractionTarget = null;
                ActiveInteractionTargetSlot = -1;
                ActiveInteractionTargetState = null;
                ActiveInteractionTargetName = null;
                ActiveInteractionPromptText = null;
                return;
            }

            double playerX = state.X;
            double playerZ = state.Z;
            float maxDistSq = 2.5f * 2.5f;

            int closestSlot = -1;
            float closestDistSq = maxDistSq;

            for (int i = 0; i < habitat.Residents.Length; i++)
            {
                if (i == ResidentSlot) continue;
                var res = habitat.Residents[i];
                if (res == null || res.Departed) continue;

                // Vertical constraint (Mathf.Abs((float)(res.Y - state.Y)) <= 3.0f) to prevent cross-elevation / cliff exploits
                if (Mathf.Abs((float)(res.Y - state.Y)) > 3.0f) continue;

                double dx = res.X - playerX;
                double dz = res.Z - playerZ;
                float dSq = (float)(dx * dx + dz * dz);
                if (dSq <= closestDistSq)
                {
                    closestDistSq = dSq;
                    closestSlot = i;
                }
            }

            if (closestSlot >= 0)
            {
                var targetState = habitat.Residents[closestSlot];
                var targetProfile = runner?.Experiment?.Profiles != null ? System.Array.Find(runner.Experiment.Profiles, p => p?.Traits != null && p.Traits.Id == targetState.ProfileId) : null;
                string targetName = targetProfile?.Traits?.DisplayName ?? targetState.ProfileId;

                SurvivorView targetView = null;
                for (int v = 0; v < AllViews.Count; v++)
                {
                    var av = AllViews[v];
                    if (av != null && av.ResidentSlot == closestSlot && (av.Village == Village || av.Village == null))
                    {
                        targetView = av;
                        break;
                    }
                }

                HasActiveInteractionPrompt = true;
                ActiveInteractionTarget = targetView;
                ActiveInteractionTargetSlot = closestSlot;
                ActiveInteractionTargetState = targetState;
                ActiveInteractionTargetName = targetName;

                if (!targetState.Alive)
                {
                    ActiveInteractionPromptText = $"[E] Search Corpse / تفتيش جثة {targetName}";
                }
                else if (targetState.IsUnconscious)
                {
                    ActiveInteractionPromptText = $"[E] Search Knocked Out / تفتيش {targetName}";
                }
                else if (targetState.Action == SurvivalAction.Sleeping)
                {
                    ActiveInteractionPromptText = $"[E] Wake Up / إيقاظ {targetName}";
                }
                else
                {
                    ActiveInteractionPromptText = $"[E] Speak / محادثة مع {targetName}";
                }

                var k = UnityEngine.InputSystem.Keyboard.current;
                if (k != null && k.eKey.wasPressedThisFrame)
                {
                    ExecuteProximityInteraction(closestSlot, targetState, targetName);
                }
            }
            else
            {
                // Check environmental interactions: Warehouse Looting & Wild Foraging
                bool environmentalFound = false;
                var k = UnityEngine.InputSystem.Keyboard.current;
                var habDef = runner?.Experiment?.Habitats != null && Village != null 
                    ? System.Array.Find(runner.Experiment.Habitats, h => h != null && h.VillageId == Village.VillageId) 
                    : null;

                // 1. Warehouse Looting
                bool nearWarehouse = false;
                if (habDef != null && (habDef.HasPublicWarehouse || habDef.HasMarket || habDef.MarketX != 0 || habDef.MarketZ != 0))
                {
                    double dwh = (state.X - habDef.MarketX) * (state.X - habDef.MarketX) + (state.Z - habDef.MarketZ) * (state.Z - habDef.MarketZ);
                    if (dwh <= 3.5 * 3.5) nearWarehouse = true;
                }

                if (nearWarehouse)
                {
                    environmentalFound = true;
                    HasActiveInteractionPrompt = true;
                    ActiveInteractionTarget = null;
                    ActiveInteractionTargetSlot = -2;
                    ActiveInteractionTargetState = null;
                    ActiveInteractionTargetName = "Warehouse";
                    ActiveInteractionPromptText = "[E] Loot Warehouse / تفتيش المستودع";
                    if (k != null && k.eKey.wasPressedThisFrame)
                    {
                        ExecuteWarehouseLootInteraction();
                    }
                }

                // 2. Wild Herb Foraging
                if (!environmentalFound)
                {
                    bool questNeedsHerb = false;
                    if (boundSimulation != null && boundSimulation.TryGetActiveQuest(out var curQ))
                    {
                        if (curQ.ItemRequired == "MountainHerb" || curQ.ObjectiveType == QuestObjectiveType.ForageWild)
                        {
                            questNeedsHerb = !state.HasQuestItem("MountainHerb");
                        }
                    }

                    if (questNeedsHerb)
                    {
                        bool inForagingArea = false;
                        if (habDef != null && habDef.Resources != null)
                        {
                            for (int r = 0; r < habDef.Resources.Length; r++)
                            {
                                var resSite = habDef.Resources[r];
                                if (resSite != null && resSite.Kind == ResourceKind.Food)
                                {
                                    double dr = (state.X - resSite.X) * (state.X - resSite.X) + (state.Z - resSite.Z) * (state.Z - resSite.Z);
                                    if (dr <= 4.0 * 4.0) { inForagingArea = true; break; }
                                }
                            }
                        }
                        if (!inForagingArea && (state.X * state.X + state.Z * state.Z >= 12.0 * 12.0 || state.Y >= 1.5))
                        {
                            inForagingArea = true;
                        }

                        if (inForagingArea)
                        {
                            environmentalFound = true;
                            HasActiveInteractionPrompt = true;
                            ActiveInteractionTarget = null;
                            ActiveInteractionTargetSlot = -3;
                            ActiveInteractionTargetState = null;
                            ActiveInteractionTargetName = "Wild Herb";
                            ActiveInteractionPromptText = "[E] Forage Mountain Herb / جني الأعشاب الجبلية";
                            if (k != null && k.eKey.wasPressedThisFrame)
                            {
                                ExecuteWildForageInteraction();
                            }
                        }
                    }
                }

                if (!environmentalFound)
                {
                    HasActiveInteractionPrompt = false;
                    ActiveInteractionTarget = null;
                    ActiveInteractionTargetSlot = -1;
                    ActiveInteractionTargetState = null;
                    ActiveInteractionTargetName = null;
                    ActiveInteractionPromptText = null;
                }
            }
        }

        public void ExecuteProximityInteraction(int targetSlot, SurvivorState targetState, string targetName)
        {
            if (boundSimulation == null || Village == null || Profile?.Traits == null) return;

            if (!targetState.Alive || targetState.IsUnconscious)
            {
                string clue;
                bool ok = boundSimulation.InvestigateCorpse(Village.VillageId, Profile.Traits.Id, targetState.ProfileId, out clue);
                if (ok && !string.IsNullOrEmpty(clue))
                {
                    var hud = FindAnyObjectByType<SocialJournalHud>();
                    if (hud != null) hud.LogForensicClue(clue);
                }
            }
            else
            {
                string outcome;
                if (boundSimulation.AdvanceQuestDeliver(Village.VillageId, Profile.Traits.Id, targetState.ProfileId, out outcome))
                {
                    var hud = FindAnyObjectByType<SocialJournalHud>();
                    if (hud != null) hud.LogForensicClue(outcome);
                    return;
                }

                string response;
                if (boundSimulation.AdvanceQuestDialogue(Village.VillageId, Profile.Traits.Id, targetState.ProfileId, out response))
                {
                    var hud = FindAnyObjectByType<SocialJournalHud>();
                    if (hud != null) hud.LogForensicClue(response);
                    return;
                }

                var hudRef = FindAnyObjectByType<SocialJournalHud>();
                if (hudRef != null)
                {
                    hudRef.SelectCharacter(targetSlot);
                }
            }
        }

        public void ExecuteWarehouseLootInteraction()
        {
            if (boundSimulation == null || Village == null || Profile?.Traits == null) return;
            if (boundSimulation.AdvanceQuestWarehouseLoot(Village.VillageId, Profile.Traits.Id, "MountainHerb", out string lootResult))
            {
                var hud = FindAnyObjectByType<SocialJournalHud>();
                if (hud != null) hud.LogForensicClue(lootResult);
            }
            else
            {
                var hud = FindAnyObjectByType<SocialJournalHud>();
                if (hud != null && !string.IsNullOrEmpty(lootResult)) hud.LogForensicClue(lootResult);
            }
        }

        public void ExecuteWildForageInteraction()
        {
            if (boundSimulation == null || Village == null || Profile?.Traits == null) return;
            if (boundSimulation.AdvanceQuestForage(Village.VillageId, Profile.Traits.Id, state.X, state.Z, out string forageResult))
            {
                var hud = FindAnyObjectByType<SocialJournalHud>();
                if (hud != null) hud.LogForensicClue(forageResult);
            }
            else
            {
                var hud = FindAnyObjectByType<SocialJournalHud>();
                if (hud != null && !string.IsNullOrEmpty(forageResult)) hud.LogForensicClue(forageResult);
            }
        }
    }
}



