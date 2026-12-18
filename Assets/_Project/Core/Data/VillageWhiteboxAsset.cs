using System;
using Core.Simulation;
using UnityEngine;

namespace Core.Data
{
    [Serializable]
    public struct RecoveryAnchorSeed
    {
        public byte Kind;
        public Vector3 Position;
        public float Yaw;
        public string Label;
    }

    [Serializable]
    public struct SecuritySlotSeed
    {
        public BreachKind BreachKind;
        public short ZoneId;
        public byte SlotKind;
        public Vector3 Position;
        public float Yaw;
        public string Label;
    }

    [CreateAssetMenu(fileName = "VillageWhiteboxAsset", menuName = "Core/Data/Village Whitebox Asset")]
    public sealed class VillageWhiteboxAsset : ScriptableObject
    {
        [Header("Node Identity & Seed")]
        public int PersistentNodeId = 1;
        public byte EraId = 0;
        public ulong WorldSeed = 1337UL;
        [Range(1, SimWorld.MaxResidentsPerNode)]
        public int ResidentCount = 48;
        public float MapX = 0f;
        public float MapY = 0f;

        [Header("Initial Pillar Health (0-100)")]
        [Range(0f, 100f)] public float P0Governance = 60f;
        [Range(0f, 100f)] public float P1Security = 65f;
        [Range(0f, 100f)] public float P2Supply = 55f;
        [Range(0f, 100f)] public float P3Health = 70f;
        [Range(0f, 100f)] public float P4Information = 50f;
        [Range(0f, 100f)] public float P5Underworld = 40f;

        [Header("Whitebox Scene Roster")]
        public int CompanionCount = 2;
        public int GuardCount = 6;
        public int ArmoredGuardCount = 2;
        public int CivilianCount = 12;

        [Header("Phase 3 Anchors & Security Adaptation Seeds")]
        public RecoveryAnchorSeed[] RecoveryAnchors = Array.Empty<RecoveryAnchorSeed>();
        public SecuritySlotSeed[] SecuritySlots = Array.Empty<SecuritySlotSeed>();

        public NodeSeed ToNodeSeed()
        {
            return new NodeSeed
            {
                PersistentNodeId = PersistentNodeId,
                EraId = EraId,
                MapX = MapX,
                MapY = MapY,
                ResidentCount = ResidentCount,
                P0 = P0Governance,
                P1 = P1Security,
                P2 = P2Supply,
                P3 = P3Health,
                P4 = P4Information,
                P5 = P5Underworld
            };
        }

        public static VillageWhiteboxAsset CreateRuntimeDefault()
        {
            VillageWhiteboxAsset asset = CreateInstance<VillageWhiteboxAsset>();
            asset.hideFlags = HideFlags.DontSave;
            return asset;
        }
    }
}
