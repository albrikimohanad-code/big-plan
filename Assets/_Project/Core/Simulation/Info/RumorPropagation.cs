using System;

namespace Core.Simulation
{
    public static class RumorPropagation
    {
        public static float BlameProbability(float repTrust, in SimConfig k)
        {
            if (repTrust >= -50f)
            {
                return 0f;
            }
            return SimMath.Clamp((-repTrust - 50f) / 70f, 0f, k.BlameMax);
        }

        public static int Emit(SimWorld w, in InfoPacket p)
        {
            if (w == null || w.Packets == null || w.Packets.Length == 0)
            {
                return -1;
            }

            int cap = w.Packets.Length;
            int idx = w.PacketHead % cap;
            if (idx < 0)
            {
                idx += cap;
            }

            w.Packets[idx] = p;
            w.PacketHead = (idx + 1) % cap;
            return idx;
        }

        public static void HourStep(SimWorld w)
        {
            if (w == null || w.Characters == null || w.Rumors == null || w.Packets == null)
            {
                return;
            }

            float decay = SimMath.Clamp(w.Config.RumorDecay, 0f, 1f);
            long tick = w.Clock.Tick;
            ulong seed = w.Rng.WorldSeed;
            int cap = w.Packets.Length;

            for (int n = 0; n < w.NodeCount; n++)
            {
                ref WorldNodeRecord node = ref w.Nodes[n];
                if (node.Type != (byte)NodeType.Playable || node.CharBlockStart < 0)
                {
                    continue;
                }

                int start = node.CharBlockStart;
                int end = start + SimWorld.SlotsPerPlayableNode;
                if (end > w.CharacterCount)
                {
                    end = w.CharacterCount;
                }

                for (int c = start; c < end; c++)
                {
                    ref CharacterRecord ch = ref w.Characters[c];
                    if (ch.Life != (byte)LifeState.Alive || ch.RumorCount == 0)
                    {
                        continue;
                    }

                    int rBase = SimWorld.RumorBase(c);
                    int bestSlot = -1;
                    float bestConf = 0.05f;

                    for (int s = 0; s < SimWorld.RumorSlots; s++)
                    {
                        ref TransientRumor tr = ref w.Rumors[rBase + s];
                        if (tr.Confidence <= 0f)
                        {
                            continue;
                        }

                        if (tr.HeardTick < tick && tr.Confidence > bestConf && tr.Hops < 6)
                        {
                            bestConf = tr.Confidence;
                            bestSlot = s;
                        }

                        // Gentle aging decay on old rumors
                        if (tick - tr.HeardTick >= 60)
                        {
                            tr.Confidence = SimMath.Clamp(tr.Confidence * decay, 0f, 1f);
                            if (tr.Confidence < 0.02f)
                            {
                                tr.Confidence = 0f;
                            }
                        }
                    }

                    if (bestSlot < 0)
                    {
                        continue;
                    }

                    int edgeBegin = w.EdgeBegin(c);
                    int edgeEnd = w.EdgeEnd(c);
                    int edgeCount = edgeEnd - edgeBegin;
                    if (edgeCount <= 0)
                    {
                        continue;
                    }

                    float pickUnit = DetRng.Unit(seed, ch.CharacterId, tick, DetRng.ChRumor);
                    int pickOffset = (int)(pickUnit * edgeCount);
                    if (pickOffset >= edgeCount)
                    {
                        pickOffset = edgeCount - 1;
                    }

                    ref RelationshipEdge edge = ref w.Edges[edgeBegin + pickOffset];
                    int targetIdx = FindCharIndex(w, edge.TargetId);
                    if (targetIdx < 0 || targetIdx == c)
                    {
                        continue;
                    }

                    ref CharacterRecord target = ref w.Characters[targetIdx];
                    if (target.Life != (byte)LifeState.Alive)
                    {
                        continue;
                    }

                    ref TransientRumor src = ref w.Rumors[rBase + bestSlot];
                    float newConf = SimMath.Clamp(bestConf * decay, 0f, 1f);
                    if (newConf < 0.02f)
                    {
                        continue;
                    }

                    int tBase = SimWorld.RumorBase(targetIdx);
                    bool alreadyHeard = false;
                    int writeSlot = 0;
                    long oldestTick = long.MaxValue;
                    bool foundEmpty = false;
                    for (int ts = 0; ts < SimWorld.RumorSlots; ts++)
                    {
                        ref TransientRumor existing = ref w.Rumors[tBase + ts];
                        if (existing.Confidence > 0f && existing.PacketIndex == src.PacketIndex)
                        {
                            alreadyHeard = true;
                            break;
                        }
                        if (existing.Confidence <= 0f)
                        {
                            if (!foundEmpty)
                            {
                                foundEmpty = true;
                                writeSlot = ts;
                            }
                        }
                        else if (!foundEmpty && existing.HeardTick < oldestTick)
                        {
                            oldestTick = existing.HeardTick;
                            writeSlot = ts;
                        }
                    }

                    if (alreadyHeard)
                    {
                        continue;
                    }

                    ref TransientRumor dst = ref w.Rumors[tBase + writeSlot];
                    dst.PacketIndex = src.PacketIndex;
                    dst.SubjectId = src.SubjectId;
                    dst.Confidence = newConf;
                    dst.HeardTick = tick;
                    dst.EventType = src.EventType;
                    dst.Hops = (byte)(src.Hops < 255 ? src.Hops + 1 : 255);
                    dst.Pad = 0;

                    if (target.RumorCount < SimWorld.RumorSlots)
                    {
                        target.RumorCount++;
                    }
                    else if (target.RumorCount > SimWorld.RumorSlots)
                    {
                        target.RumorCount = SimWorld.RumorSlots;
                    }

                    int pIdx = src.PacketIndex;
                    if (pIdx >= 0 && pIdx < cap)
                    {
                        ref InfoPacket pkt = ref w.Packets[pIdx];
                        int targetNode = target.CurrentNode;
                        if (targetNode < 0 || targetNode >= w.NodeCount)
                        {
                            targetNode = n;
                        }

                        bool attributedToPlayer = pkt.AttributedActorId == -2 || pkt.ActorId == -2;
                        if (pkt.ActorId == -1 && !attributedToPlayer)
                        {
                            float pBlame = BlameProbability(w.Nodes[targetNode].RepTrust, in w.Config);
                            float roll = DetRng.Unit(seed, target.CharacterId, tick + pIdx, DetRng.ChRumor);
                            if (roll < pBlame)
                            {
                                attributedToPlayer = true;
                            }
                        }

                        if (attributedToPlayer)
                        {
                            ref PlayerRelationRecord rel = ref w.PlayerRelations[targetIdx];
                            PsycheMath.UpdatePerceivedEthics(ref rel.PerceivedEthics, in pkt.Action, pkt.Alpha, newConf);
                            if (pkt.Severity > 0f)
                            {
                                float loyalty = SimMath.Clamp01((rel.TDeep + 100f) * 0.005f);
                                FriendshipModel.ApplyCrimeRumor(ref rel, pkt.Severity * newConf, loyalty, in w.Config);
                            }
                        }
                    }
                }
            }
        }

        private static int FindCharIndex(SimWorld w, int characterId)
        {
            if (characterId >= 0 && characterId < w.CharacterCount && w.Characters[characterId].CharacterId == characterId)
            {
                return characterId;
            }
            for (int i = 0; i < w.CharacterCount; i++)
            {
                if (w.Characters[i].CharacterId == characterId)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
