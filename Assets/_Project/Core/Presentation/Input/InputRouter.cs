using UnityEngine;
using UnityEngine.InputSystem;

namespace Core.Presentation
{
    public enum InputMode : byte
    {
        GameplayDirect = 0,
        TacticalPlanning = 1,
        UiInvestigation = 2
    }

    public sealed class InputRouter : MonoBehaviour
    {
        public const string GameplayMapName = "Gameplay_Direct";
        public const string TacticalMapName = "Tactical_Planning";
        public const string UiMapName = "UI_Investigation";

        public InputActionAsset Asset;
        public InputMode DefaultMode = InputMode.GameplayDirect;

        private InputMode _mode = InputMode.GameplayDirect;
        private bool _bound;

        private InputActionMap _gameplayMap;
        private InputActionMap _tacticalMap;
        private InputActionMap _uiMap;

        // Gameplay_Direct actions
        private InputAction _gpMove;
        private InputAction _gpCamRotate;
        private InputAction _gpCrouch;
        private InputAction _gpCoverSnap;
        private InputAction _gpInteract;
        private InputAction _gpSkill1;
        private InputAction _gpSkill2;
        private InputAction _gpSkill3;
        private InputAction _gpSkillSpecialist;
        private InputAction _gpCycleAction;
        private InputAction _gpSwitchCharacter;
        private InputAction _gpToggleTactical;
        private InputAction _gpToggleInvestigation;

        // Tactical_Planning actions
        private InputAction _tpExitTactical;
        private InputAction _tpToggleSlowMo;
        private InputAction _tpPointerPosition;
        private InputAction _tpSelectAndOrder;
        private InputAction _tpCancelOrder;
        private InputAction _tpSelectSlot1;
        private InputAction _tpSelectSlot2;
        private InputAction _tpSelectSlot3;
        private InputAction _tpCycleOrderAction;
        private InputAction _tpExecuteSync;
        private InputAction _tpCameraPan;

        // UI_Investigation actions
        private InputAction _uiClose;
        private InputAction _uiPoint;
        private InputAction _uiClick;
        private InputAction _uiCancel;
        private InputAction _uiNavigate;

        public InputMode Mode
        {
            get { return _mode; }
        }

        public bool IsBound
        {
            get { return _bound; }
        }

        // Gameplay_Direct read-only accessors (zero GC)
        public Vector2 Move { get { return ReadVector2(_gpMove); } }
        public float CamYaw { get { return ReadFloat(_gpCamRotate); } }
        public bool CrouchHeld { get { return IsPressed(_gpCrouch); } }
        public bool CrouchPressed { get { return WasPressedThisFrame(_gpCrouch); } }
        public bool CoverSnapHeld { get { return IsPressed(_gpCoverSnap); } }
        public bool CoverSnapPressed { get { return WasPressedThisFrame(_gpCoverSnap); } }
        public bool InteractPressed { get { return WasPressedThisFrame(_gpInteract); } }
        public bool Skill1Pressed { get { return WasPressedThisFrame(_gpSkill1); } }
        public bool Skill2Pressed { get { return WasPressedThisFrame(_gpSkill2); } }
        public bool Skill3Pressed { get { return WasPressedThisFrame(_gpSkill3); } }
        public bool SkillSpecialistPressed { get { return WasPressedThisFrame(_gpSkillSpecialist); } }
        public bool CycleActionPressed { get { return WasPressedThisFrame(_gpCycleAction); } }
        public bool SwitchCharacterPressed { get { return WasPressedThisFrame(_gpSwitchCharacter); } }
        public bool ToggleTacticalPressed { get { return WasPressedThisFrame(_gpToggleTactical); } }
        public bool ToggleInvestigationPressed { get { return WasPressedThisFrame(_gpToggleInvestigation); } }

        // Tactical_Planning read-only accessors (zero GC)
        public bool ExitTacticalPressed { get { return WasPressedThisFrame(_tpExitTactical); } }
        public bool ToggleSlowMoPressed { get { return WasPressedThisFrame(_tpToggleSlowMo); } }
        public Vector2 PointerPosition { get { return ReadVector2(_tpPointerPosition); } }
        public bool SelectAndOrderPressed { get { return WasPressedThisFrame(_tpSelectAndOrder); } }
        public bool CancelOrderPressed { get { return WasPressedThisFrame(_tpCancelOrder); } }
        public bool SelectSlot1Pressed { get { return WasPressedThisFrame(_tpSelectSlot1); } }
        public bool SelectSlot2Pressed { get { return WasPressedThisFrame(_tpSelectSlot2); } }
        public bool SelectSlot3Pressed { get { return WasPressedThisFrame(_tpSelectSlot3); } }
        public float CycleOrderAction { get { return ReadFloat(_tpCycleOrderAction); } }
        public bool ExecuteSyncPressed { get { return WasPressedThisFrame(_tpExecuteSync); } }
        public Vector2 CameraPan { get { return ReadVector2(_tpCameraPan); } }

        // UI_Investigation read-only accessors (zero GC)
        public bool CloseUiPressed { get { return WasPressedThisFrame(_uiClose); } }
        public Vector2 UiPoint { get { return ReadVector2(_uiPoint); } }
        public bool UiClickPressed { get { return WasPressedThisFrame(_uiClick); } }
        public bool UiCancelPressed { get { return WasPressedThisFrame(_uiCancel); } }
        public Vector2 UiNavigate { get { return ReadVector2(_uiNavigate); } }

        private void Awake()
        {
            _mode = DefaultMode;
            BindAsset(Asset);
        }

        private void OnEnable()
        {
            if (!_bound && Asset != null)
            {
                BindAsset(Asset);
            }
            SetMode(_mode);
        }

        private void OnDisable()
        {
            if (_gameplayMap != null) _gameplayMap.Disable();
            if (_tacticalMap != null) _tacticalMap.Disable();
            if (_uiMap != null) _uiMap.Disable();
        }

        public void BindAsset(InputActionAsset asset)
        {
            Asset = asset;
            _bound = false;

            _gameplayMap = null;
            _tacticalMap = null;
            _uiMap = null;

            _gpMove = null;
            _gpCamRotate = null;
            _gpCrouch = null;
            _gpCoverSnap = null;
            _gpInteract = null;
            _gpSkill1 = null;
            _gpSkill2 = null;
            _gpSkill3 = null;
            _gpSkillSpecialist = null;
            _gpCycleAction = null;
            _gpSwitchCharacter = null;
            _gpToggleTactical = null;
            _gpToggleInvestigation = null;

            _tpExitTactical = null;
            _tpToggleSlowMo = null;
            _tpPointerPosition = null;
            _tpSelectAndOrder = null;
            _tpCancelOrder = null;
            _tpSelectSlot1 = null;
            _tpSelectSlot2 = null;
            _tpSelectSlot3 = null;
            _tpCycleOrderAction = null;
            _tpExecuteSync = null;
            _tpCameraPan = null;

            _uiClose = null;
            _uiPoint = null;
            _uiClick = null;
            _uiCancel = null;
            _uiNavigate = null;

            if (Asset == null)
            {
                return;
            }

            _gameplayMap = Asset.FindActionMap(GameplayMapName, false);
            _tacticalMap = Asset.FindActionMap(TacticalMapName, false);
            _uiMap = Asset.FindActionMap(UiMapName, false);

            if (_gameplayMap != null)
            {
                _gpMove = _gameplayMap.FindAction("Move", false);
                _gpCamRotate = _gameplayMap.FindAction("CameraRotate", false);
                _gpCrouch = _gameplayMap.FindAction("Crouch", false);
                _gpCoverSnap = _gameplayMap.FindAction("CoverSnap", false);
                _gpInteract = _gameplayMap.FindAction("Interact", false);
                _gpSkill1 = _gameplayMap.FindAction("Skill1", false);
                _gpSkill2 = _gameplayMap.FindAction("Skill2", false);
                _gpSkill3 = _gameplayMap.FindAction("Skill3", false);
                _gpSkillSpecialist = _gameplayMap.FindAction("SkillSpecialist", false);
                _gpCycleAction = _gameplayMap.FindAction("CycleAction", false);
                _gpSwitchCharacter = _gameplayMap.FindAction("SwitchCharacter", false);
                _gpToggleTactical = _gameplayMap.FindAction("ToggleTactical", false);
                _gpToggleInvestigation = _gameplayMap.FindAction("ToggleInvestigation", false);
            }

            if (_tacticalMap != null)
            {
                _tpExitTactical = _tacticalMap.FindAction("ExitTactical", false);
                _tpToggleSlowMo = _tacticalMap.FindAction("ToggleSlowMo", false);
                _tpPointerPosition = _tacticalMap.FindAction("PointerPosition", false);
                _tpSelectAndOrder = _tacticalMap.FindAction("SelectAndOrder", false);
                _tpCancelOrder = _tacticalMap.FindAction("CancelOrder", false);
                _tpSelectSlot1 = _tacticalMap.FindAction("SelectSlot1", false);
                _tpSelectSlot2 = _tacticalMap.FindAction("SelectSlot2", false);
                _tpSelectSlot3 = _tacticalMap.FindAction("SelectSlot3", false);
                _tpCycleOrderAction = _tacticalMap.FindAction("CycleOrderAction", false);
                _tpExecuteSync = _tacticalMap.FindAction("ExecuteSync", false);
                _tpCameraPan = _tacticalMap.FindAction("CameraPan", false);
            }

            if (_uiMap != null)
            {
                _uiClose = _uiMap.FindAction("CloseUI", false);
                _uiPoint = _uiMap.FindAction("Point", false);
                _uiClick = _uiMap.FindAction("Click", false);
                _uiCancel = _uiMap.FindAction("Cancel", false);
                _uiNavigate = _uiMap.FindAction("Navigate", false);
            }

            _bound = _gameplayMap != null && _tacticalMap != null && _uiMap != null;
            ApplyModeMaps(_mode);
        }

        public void SetMode(InputMode m)
        {
            _mode = m;
            ApplyModeMaps(m);

            SimBridge bridge = SimBridge.Instance;
            if (bridge != null && bridge.IsInitialized)
            {
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.InputModeChanged,
                    ActorCharIdx = -1,
                    TargetCharIdx = -1,
                    AuxInt = (int)m,
                    Value = 0f,
                    WorldPos = Vector3.zero,
                    SimTick = bridge.Clock.Tick
                };
                bridge.Bus.Publish(in evt);
            }
        }

        public bool IsMapEnabled(InputMode m)
        {
            switch (m)
            {
                case InputMode.GameplayDirect:
                    return _gameplayMap != null && _gameplayMap.enabled;
                case InputMode.TacticalPlanning:
                    return _tacticalMap != null && _tacticalMap.enabled;
                case InputMode.UiInvestigation:
                    return _uiMap != null && _uiMap.enabled;
                default:
                    return false;
            }
        }

        public int EnabledCoreMapCount()
        {
            int count = 0;
            if (_gameplayMap != null && _gameplayMap.enabled) count++;
            if (_tacticalMap != null && _tacticalMap.enabled) count++;
            if (_uiMap != null && _uiMap.enabled) count++;
            return count;
        }

        private void ApplyModeMaps(InputMode m)
        {
            if (_gameplayMap != null) _gameplayMap.Disable();
            if (_tacticalMap != null) _tacticalMap.Disable();
            if (_uiMap != null) _uiMap.Disable();

            switch (m)
            {
                case InputMode.GameplayDirect:
                    if (_gameplayMap != null) _gameplayMap.Enable();
                    break;
                case InputMode.TacticalPlanning:
                    if (_tacticalMap != null) _tacticalMap.Enable();
                    break;
                case InputMode.UiInvestigation:
                    if (_uiMap != null) _uiMap.Enable();
                    break;
            }
        }

        private static Vector2 ReadVector2(InputAction action)
        {
            return action != null ? action.ReadValue<Vector2>() : Vector2.zero;
        }

        private static float ReadFloat(InputAction action)
        {
            return action != null ? action.ReadValue<float>() : 0f;
        }

        private static bool IsPressed(InputAction action)
        {
            return action != null && action.IsPressed();
        }

        private static bool WasPressedThisFrame(InputAction action)
        {
            return action != null && action.WasPressedThisFrame();
        }
    }
}
