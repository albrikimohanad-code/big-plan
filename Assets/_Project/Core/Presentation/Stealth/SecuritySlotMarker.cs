using Core.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    public enum SecuritySlotKind : byte
    {
        Barricade = 0,
        ExtraLantern = 1,
        PatrolShift = 2,
        ArmoredReinforcement = 3
    }

    /// <summary>
    /// Pre-authored enemy adaptation slot in Whitebox_Village01.unity.
    /// Barricades toggle a pre-placed carving NavMeshObstacle (zero runtime NavMesh rebakes).
    /// Extra lanterns strictly enforce LightShadows.None.
    /// </summary>
    public sealed class SecuritySlotMarker : MonoBehaviour
    {
        public BreachKind BreachKind = BreachKind.Night;
        public short ZoneId;
        public SecuritySlotKind SlotKind = SecuritySlotKind.Barricade;
        public string Label;
        public GameObject VisualRoot;
        public NavMeshObstacle Obstacle;
        public Light ExtraLight;

        [SerializeField] private bool _isActivated;

        public bool IsActivated
        {
            get { return _isActivated; }
        }

        private void Awake()
        {
            EnforceInvariants();
            ApplyVisualState(_isActivated);
        }

        public void EnforceInvariants()
        {
            gameObject.isStatic = false;

            if (Obstacle != null)
            {
                Obstacle.carving = true;
                Obstacle.carveOnlyStationary = true;
            }

            if (ExtraLight != null)
            {
                ExtraLight.shadows = LightShadows.None;
            }
        }

        public void SetActivated(bool active)
        {
            _isActivated = active;
            EnforceInvariants();
            ApplyVisualState(active);
        }

        private void ApplyVisualState(bool active)
        {
            if (VisualRoot != null)
            {
                VisualRoot.SetActive(active);
            }

            if (Obstacle != null)
            {
                Obstacle.enabled = active;
            }

            if (ExtraLight != null)
            {
                ExtraLight.shadows = LightShadows.None;
                ExtraLight.enabled = active;
            }
        }
    }
}
