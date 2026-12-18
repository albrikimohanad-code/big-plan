namespace Core.Simulation
{
    public static class SimCommands
    {
        public const int PlayerActorId = -2; // -1 reserved for unknown actor

        public static void SetTimeMode(SimScheduler s, float scale)
        {
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale < 0f)
            {
                scale = 0f;
            }
            s.World.Clock.Scale = scale;
        }

        public static void PlayerInteract(SimScheduler s, int c, float baseDelta)
        {
            SimWorld w = s.World;
            if (c < 0 || c >= w.CharacterCount)
            {
                return;
            }
            ref CharacterRecord ch = ref w.Characters[c];
            if (ch.Life == (byte)LifeState.Dead)
            {
                return;
            }
            int nodeIdx = ch.CurrentNode;
            if (nodeIdx < 0 || nodeIdx >= w.NodeCount)
            {
                return;
            }
            ref PlayerRelationRecord rel = ref w.PlayerRelations[c];
            FriendshipModel.ApplyInteraction(ref rel, baseDelta, in w.Config);
            rel.LastInteractionTick = w.Clock.Tick;
            rel.Bond = (byte)FriendshipModel.EvaluateBond(in ch, ref rel, w.Nodes[nodeIdx].RepTrust, in w.Config);
        }

        public static void ReportPlayerAction(SimScheduler s, int node, int witness, in Vec4f action, float alpha, float severity, bool actorKnown)
        {
            SimWorld w = s.World;
            if (node < 0 || node >= w.NodeCount)
            {
                return;
            }

            int actorId = actorKnown ? PlayerActorId : -1;
            InfoPacket pkt = new InfoPacket
            {
                ActorId = actorId,
                AttributedActorId = actorId,
                VictimId = -1,
                Node = (short)node,
                EventType = SimEventKind.CrimeWitnessed,
                Hops = 0,
                Severity = SimMath.Clamp01(severity),
                Alpha = SimMath.Clamp01(alpha),
                Confidence = actorKnown ? 1f : 0.6f,
                Action = action,
                OriginTick = w.Clock.Tick
            };
            int packetIdx = RumorPropagation.Emit(w, in pkt);

            if (witness >= 0 && witness < w.CharacterCount && w.Characters[witness].Life != (byte)LifeState.Dead)
            {
                SeedRumorSlot(w, witness, packetIdx, in pkt);

                ref CharacterRecord ch = ref w.Characters[witness];
                ref PlayerRelationRecord rel = ref w.PlayerRelations[witness];
                int curNodeIdx = ch.CurrentNode >= 0 && ch.CurrentNode < w.NodeCount ? ch.CurrentNode : node;
                ref readonly WorldNodeRecord curNode = ref w.Nodes[curNodeIdx];

                if (actorKnown)
                {
                    Vec4f prevEthics = rel.PerceivedEthics;
                    PsycheMath.UpdatePerceivedEthics(ref rel.PerceivedEthics, in action, pkt.Alpha, pkt.Confidence);
                    float dNorm = EthicsDeltaNorm(in prevEthics, in rel.PerceivedEthics);
                    if (severity > 0f)
                    {
                        float loyalty = SimMath.Clamp01((rel.TDeep + 100f) / 200f);
                        FriendshipModel.ApplyCrimeRumor(ref rel, pkt.Severity, loyalty, in w.Config);
                    }
                    CheckDeceptionBetrayal(in ch, ref rel, in curNode, dNorm, in w.Config);
                }
                else
                {
                    float blame = RumorPropagation.BlameProbability(curNode.RepTrust, in w.Config);
                    if (blame > 0f && severity > 0f)
                    {
                        float roll = DetRng.Unit(w.Rng.WorldSeed, ch.CharacterId, w.Clock.Tick, DetRng.ChRumor);
                        if (roll < blame)
                        {
                            Vec4f prevEthics = rel.PerceivedEthics;
                            PsycheMath.UpdatePerceivedEthics(ref rel.PerceivedEthics, in action, pkt.Alpha, pkt.Confidence * blame);
                            float dNorm = EthicsDeltaNorm(in prevEthics, in rel.PerceivedEthics);
                            float loyalty = SimMath.Clamp01((rel.TDeep + 100f) / 200f);
                            FriendshipModel.ApplyCrimeRumor(ref rel, pkt.Severity * blame, loyalty, in w.Config);
                            CheckDeceptionBetrayal(in ch, ref rel, in curNode, dNorm, in w.Config);
                        }
                    }
                }
            }
        }

        internal static void SeedRumorSlot(SimWorld w, int charIdx, int packetIdx, in InfoPacket pkt)
        {
            if (packetIdx < 0 || charIdx < 0 || charIdx >= w.CharacterCount || w.Rumors == null)
            {
                return;
            }
            ref CharacterRecord ch = ref w.Characters[charIdx];
            int rBase = SimWorld.RumorBase(charIdx);
            if (rBase + SimWorld.RumorSlots > w.Rumors.Length)
            {
                return;
            }

            // Dedup if character already holds this PacketIndex
            for (int s = 0; s < SimWorld.RumorSlots; s++)
            {
                if (w.Rumors[rBase + s].Confidence > 0f && w.Rumors[rBase + s].PacketIndex == packetIdx)
                {
                    return;
                }
            }

            int slot = ch.RumorCount % SimWorld.RumorSlots;
            w.Rumors[rBase + slot] = new TransientRumor
            {
                PacketIndex = packetIdx,
                SubjectId = pkt.AttributedActorId,
                Confidence = SimMath.Clamp01(pkt.Confidence),
                HeardTick = pkt.OriginTick,
                EventType = pkt.EventType,
                Hops = pkt.Hops,
                Pad = 0
            };
            ch.RumorCount = (byte)(slot + 1);
        }

        private static float EthicsDeltaNorm(in Vec4f a, in Vec4f b)
        {
            float dx = b.X - a.X;
            float dy = b.Y - a.Y;
            float dz = b.Z - a.Z;
            float dw = b.W - a.W;
            return System.MathF.Sqrt(dx * dx + dy * dy + dz * dz + dw * dw);
        }

        private static void CheckDeceptionBetrayal(
            in CharacterRecord ch,
            ref PlayerRelationRecord rel,
            in WorldNodeRecord curNode,
            float dNorm,
            in SimConfig cfg)
        {
            if (dNorm <= cfg.DeceptionJump)
            {
                return;
            }
            // Only bonded Friends or already Compromised can be pushed into betrayal via deception jump
            if (rel.Bond != (byte)BondState.Friend && rel.Bond != (byte)BondState.Compromised)
            {
                return;
            }
            float enemyPressure = SimMath.Clamp(curNode.RepFear * 0.5f, 0f, 100f);
            float kBetray = BetrayalModel.Propensity(in ch, rel.LastSFriend, enemyPressure, dNorm, in cfg);
            rel.LastKBetray = SimMath.Clamp(kBetray, 0f, 200f);
            if (kBetray >= cfg.BetrayThreshold)
            {
                rel.Bond = (byte)BondState.Compromised;
            }
        }

        public static void RemoveBlocker(SimScheduler s, int c, BlockerType b)
        {
            SimWorld w = s.World;
            if (c < 0 || c >= w.CharacterCount)
            {
                return;
            }
            ref BlockedGoal g = ref w.Goals[c];
            if (g.Blocker != (byte)b)
            {
                return;
            }
            BlockedGoalSystem.ResolveBlocker(ref g, ref w.PlayerRelations[c], b, w.Rng.WorldSeed, w.Characters[c].CharacterId, w.Clock.Tick, in w.Config);
        }

        public static void PlayerDefeated(SimScheduler s, int node, in BreachReport r)
        {
            SimWorld w = s.World;
            EnemyAdaptation.OnPlayerDefeated(w, node, in r);
            BarrierSystems.RecordChronicle(w, w.Clock.Tick, ChronicleKind.PlayerDefeat, (short)node, r.ByCharacterId, r.Kind);

            int minM = w.Config.DefeatMinMinutes;
            int maxM = w.Config.DefeatMaxMinutes;
            if (maxM < minM)
            {
                maxM = minM;
            }
            ulong span = (ulong)(maxM - minM + 1);
            int mins = minM + (int)(DetRng.Hash(w.Rng.WorldSeed, node, w.Clock.Tick, DetRng.ChDefeat) % span);
            w.Clock.RequestJump(mins, JumpReason.Defeat);
        }

        public static int RequestDefeatJumpHours(SimScheduler s, int node, in BreachReport r, int hours)
        {
            SimWorld w = s.World;
            EnemyAdaptation.OnPlayerDefeated(w, node, in r);
            BarrierSystems.RecordChronicle(w, w.Clock.Tick, ChronicleKind.PlayerDefeat, (short)node, r.ByCharacterId, r.Kind);

            if (hours < 12)
            {
                hours = 12;
            }
            else if (hours > 24)
            {
                hours = 24;
            }
            int mins = hours * 60;
            w.Clock.RequestJump(mins, JumpReason.Defeat);
            return hours;
        }

        /// <summary>
        /// Deterministic off-screen escape-vs-capture roll for living field companions on player defeat.
        /// Living companions never die off-screen; escaped companions remain Alive and captured ones transition to Captured.
        /// </summary>
        public static void ResolveCompanionDefeatRolls(
            SimScheduler s,
            float alertPressure,
            int[] companionIndices,
            int companionCount,
            out int escapedCount,
            out int capturedCount)
        {
            escapedCount = 0;
            capturedCount = 0;
            if (s == null || s.World == null || companionIndices == null || companionCount <= 0)
            {
                return;
            }

            SimWorld w = s.World;
            float clampedAlert = SimMath.Clamp(alertPressure, 0f, 100f);
            int count = companionCount;
            if (count > companionIndices.Length)
            {
                count = companionIndices.Length;
            }

            for (int i = 0; i < count; i++)
            {
                int c = companionIndices[i];
                if (c < 0 || c >= w.CharacterCount)
                {
                    continue;
                }

                ref CharacterRecord ch = ref w.Characters[c];
                if (ch.Life == (byte)LifeState.Dead || ch.Life == (byte)LifeState.Captured || ch.Life == (byte)LifeState.Missing)
                {
                    continue;
                }

                // Living or Dying companion: never kill off-screen.
                float injuryPenalty = ch.Life == (byte)LifeState.Dying ? 0.25f : 0f;
                float escapeProb = SimMath.Clamp01(0.75f - 0.005f * clampedAlert - 0.002f * ch.Fear - injuryPenalty);
                float roll = DetRng.Unit(w.Rng.WorldSeed, ch.CharacterId, w.Clock.Tick + i, DetRng.ChDefeat);

                if (roll < escapeProb)
                {
                    ch.Life = (byte)LifeState.Alive;
                    escapedCount++;
                }
                else
                {
                    ch.Life = (byte)LifeState.Captured;
                    capturedCount++;
                }
            }
        }

        public static void BeginTravel(SimScheduler s, int toNode)
        {
            int fromNode = s.ActiveNode;
            int mins = s.TravelMinutes(fromNode, toNode);
            if (mins > 0)
            {
                s.World.Clock.RequestJump(mins, JumpReason.Travel);
            }
            s.SetActiveNode(toNode);
        }

        public static void Rest(SimScheduler s, int minutes)
        {
            if (minutes < 60)
            {
                minutes = 60;
            }
            else if (minutes > 720)
            {
                minutes = 720;
            }
            s.World.Clock.RequestJump(minutes, JumpReason.Rest);
        }
    }
}
