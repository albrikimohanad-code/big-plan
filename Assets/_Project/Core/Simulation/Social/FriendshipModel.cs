namespace Core.Simulation
{
    public static class FriendshipModel
    {
        public static float Score(in CharacterRecord c, in PlayerRelationRecord r, float perceivedTrust, in SimConfig k)
        {
            float mAlign = PsycheMath.MoralAlignment(in c.Ethics, in r.PerceivedEthics, in k);
            float s = k.WInit * r.IInit
                    + k.WDeep * r.TDeep
                    + k.WAlign * mAlign
                    + k.WRep * perceivedTrust
                    - r.PPenalty;
            return SimMath.Clamp(s, -100f, 100f);
        }

        public static float SpamDampedDelta(float baseDelta, int n, in SimConfig k)
        {
            if (n < 0) n = 0;
            float nf = n;
            return baseDelta / (1f + k.SpamK * nf * nf);
        }

        public static void ApplyInteraction(ref PlayerRelationRecord r, float baseDelta, in SimConfig k)
        {
            int n = r.SpamCounter;
            float delta = SpamDampedDelta(baseDelta, n, in k);
            r.IInit = SimMath.Clamp(r.IInit + delta, -100f, 100f);
            if (r.SpamCounter < ushort.MaxValue)
            {
                r.SpamCounter++;
            }
        }

        public static void ApplyCrimeRumor(ref PlayerRelationRecord r, float severity, float loyalty, in SimConfig k)
        {
            float sev = severity < 0f ? 0f : severity;
            float loy = SimMath.Clamp01(loyalty);
            float delta = -sev * (k.FaithA - k.FaithB * loy);
            float prev = r.BFaith;
            r.BFaith = SimMath.Clamp(r.BFaith + delta, 0f, 100f);
            if (prev > 0f && r.BFaith <= 0f)
            {
                r.TDeep = SimMath.Clamp(r.TDeep * 0.5f, -100f, 100f);
            }
        }

        public static BondState EvaluateBond(in CharacterRecord c, ref PlayerRelationRecord r, float perceivedTrust, in SimConfig k)
        {
            float mAlign = PsycheMath.MoralAlignment(in c.Ethics, in r.PerceivedEthics, in k);
            float s = k.WInit * r.IInit
                    + k.WDeep * r.TDeep
                    + k.WAlign * mAlign
                    + k.WRep * perceivedTrust
                    - r.PPenalty;
            s = SimMath.Clamp(s, -100f, 100f);
            r.LastSFriend = s;

            BondState current = (BondState)r.Bond;
            if (current == BondState.Compromised)
            {
                return BondState.Compromised;
            }

            if (current == BondState.Friend)
            {
                if (s < k.BondExitS)
                {
                    BondState exitState = s <= -50f ? BondState.Hostile : BondState.Acquainted;
                    r.Bond = (byte)exitState;
                    return exitState;
                }
                return BondState.Friend;
            }

            if (s >= k.BondEnterS &&
                r.TDeep >= k.BondEnterT &&
                (mAlign >= k.BondEnterAlign || r.BFaith >= k.BondEnterFaith))
            {
                r.Bond = (byte)BondState.Friend;
                return BondState.Friend;
            }

            if (s <= -50f)
            {
                r.Bond = (byte)BondState.Hostile;
                return BondState.Hostile;
            }

            if (current == BondState.Hostile && s > -30f)
            {
                r.Bond = (byte)BondState.Acquainted;
                return BondState.Acquainted;
            }

            if (current == BondState.Stranger && (s >= 10f || r.SpamCounter > 0))
            {
                r.Bond = (byte)BondState.Acquainted;
                return BondState.Acquainted;
            }

            return current;
        }

        public static void DailyDecay(ref PlayerRelationRecord r, in SimConfig k)
        {
            int decay = k.SpamDecayPerDay;
            if (decay <= 0) return;
            if (r.SpamCounter > decay)
            {
                r.SpamCounter = (ushort)(r.SpamCounter - decay);
            }
            else
            {
                r.SpamCounter = 0;
            }
        }
    }
}
