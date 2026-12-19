using Core.Data;
using UnityEngine;
using UnityEngine.AI;

namespace Core.Presentation
{
    public enum CharacterRole : byte
    {
        Civilian = 0,
        Player = 1,
        Companion = 2,
        Guard = 3
    }

    /// <summary>
    /// Pooled primitive greybox rig (Root + Capsule body + Cube visor + overhead state quad).
    /// Visuals switch strictly via sharedMaterial from GreyboxMaterialPalette (no MaterialPropertyBlock).
    /// </summary>
    public sealed class CharacterViewRig : MonoBehaviour
    {
        public int PoolIndex = -1;
        public int CharIdx = -1;
        public int EntityId = -1;
        public CharacterRole Role = CharacterRole.Civilian;
        public bool IsArmored;
        public bool IsActive;
        public bool IsUnconscious;
        public bool IsBound;
        public bool IsHidden;
        public bool IsDying;
        public bool IsCrouched;
        public bool IsConversing;
        public GuardAlertState AlertState = GuardAlertState.Unaware;

        public Transform BodyRoot;
        public MeshRenderer BodyRenderer;
        public MeshRenderer VisorRenderer;
        public MeshRenderer StateQuadRenderer;
        public NavMeshAgent NavAgent;
        public CapsuleCollider BodyCollider;

        public void ApplyPaletteMaterial(GreyboxMaterialPalette palette)
        {
            if (palette == null || BodyRenderer == null)
            {
                return;
            }

            Material mat;
            if (IsUnconscious || IsBound)
            {
                mat = palette.Unconscious != null ? palette.Unconscious : palette.Civilian;
            }
            else if (Role == CharacterRole.Player)
            {
                mat = palette.Player;
            }
            else if (Role == CharacterRole.Companion)
            {
                mat = palette.Companion;
            }
            else if (Role == CharacterRole.Guard)
            {
                mat = palette.GetGuardStateMaterial((byte)AlertState, IsArmored);
            }
            else
            {
                mat = palette.Civilian;
            }

            if (mat != null && BodyRenderer.sharedMaterial != mat)
            {
                BodyRenderer.sharedMaterial = mat;
            }

            if (VisorRenderer != null)
            {
                Material visorMat = palette.GuardLockdown != null ? palette.GuardLockdown : palette.GuardAlert;
                if (visorMat != null && VisorRenderer.sharedMaterial != visorMat)
                {
                    VisorRenderer.sharedMaterial = visorMat;
                }
            }

            if (StateQuadRenderer != null)
            {
                if (StateQuadRenderer.sharedMaterial == null && palette.GuardSuspicious != null)
                {
                    StateQuadRenderer.sharedMaterial = palette.GuardSuspicious;
                }
                if (IsUnconscious || IsBound || IsHidden)
                {
                    StateQuadRenderer.enabled = false;
                }
                else if (Role == CharacterRole.Guard)
                {
                    bool showQuad = AlertState != GuardAlertState.Unaware;
                    StateQuadRenderer.enabled = showQuad;
                    if (showQuad)
                    {
                        Material qMat = palette.GetGuardStateMaterial((byte)AlertState, IsArmored);
                        if (qMat != null && StateQuadRenderer.sharedMaterial != qMat)
                        {
                            StateQuadRenderer.sharedMaterial = qMat;
                        }
                    }
                }
            }
        }

        public void SetPostureVisual(bool crouched, bool unconscious)
        {
            IsCrouched = crouched;
            IsUnconscious = unconscious;

            if (BodyRoot != null)
            {
                if (unconscious)
                {
                    BodyRoot.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    BodyRoot.localPosition = new Vector3(0f, 0.35f, 0f);
                    BodyRoot.localScale = Vector3.one;
                }
                else if (crouched)
                {
                    BodyRoot.localRotation = Quaternion.identity;
                    BodyRoot.localPosition = new Vector3(0f, 0.62f, 0f);
                    BodyRoot.localScale = new Vector3(1f, 0.62f, 1f);
                }
                else
                {
                    BodyRoot.localRotation = Quaternion.identity;
                    BodyRoot.localPosition = new Vector3(0f, 0.9f, 0f);
                    BodyRoot.localScale = Vector3.one;
                }
            }
        }

        public void SetHidden(bool hidden)
        {
            IsHidden = hidden;
            if (BodyRenderer != null) BodyRenderer.enabled = !hidden;
            if (VisorRenderer != null) VisorRenderer.enabled = !hidden;
            if (StateQuadRenderer != null) StateQuadRenderer.enabled = !hidden && Role == CharacterRole.Guard && AlertState != GuardAlertState.Unaware;
            if (BodyCollider != null) BodyCollider.enabled = !hidden;
            if (NavAgent != null) NavAgent.enabled = !hidden;
        }

        public void ResetForPool()
        {
            CharIdx = -1;
            EntityId = -1;
            Role = CharacterRole.Civilian;
            IsArmored = false;
            IsActive = false;
            IsUnconscious = false;
            IsBound = false;
            IsHidden = false;
            IsDying = false;
            IsCrouched = false;
            IsConversing = false;
            AlertState = GuardAlertState.Unaware;
            SetPostureVisual(false, false);
            SetHidden(false);
            if (StateQuadRenderer != null)
            {
                StateQuadRenderer.enabled = false;
                StateQuadRenderer.transform.localScale = new Vector3(0.32f, 0.32f, 0.32f);
                StateQuadRenderer.transform.localRotation = Quaternion.identity;
            }
            if (NavAgent != null)
            {
                NavAgent.enabled = false;
            }
            gameObject.SetActive(false);
        }
    }
}
