namespace Core.Simulation
{
    public static class Physiology
    {
        private const float Inv60 = 1f / 60f;

        public static void StepMinute(ref CharacterRecord c, ActionId current, in WorldNodeRecord n, in SimConfig k)
        {
            if (c.Life != (byte)LifeState.Alive)
            {
                return;
            }

            float hungerDelta = k.HungerPerHour * Inv60;
            float thirstDelta = k.ThirstPerHour * Inv60;
            float fearDelta = -k.FearDecayPerHour * Inv60;
            float stressDelta = -k.StressDecayPerHour * Inv60;
            float despairDelta = -0.02f;

            float supplyFactor = 0.5f + 0.5f * SimMath.Clamp01(n.P2 * 0.01f);

            switch (current)
            {
                case ActionId.Eat:
                    EconomySystem.ConsumeFoodOnEat(ref c, ref hungerDelta);
                    break;
                case ActionId.Drink:
                    thirstDelta -= 4.0f;
                    break;
                case ActionId.Forage:
                    hungerDelta -= 1.2f * supplyFactor;
                    thirstDelta -= 1.2f * supplyFactor;
                    break;
                case ActionId.StealFood:
                    hungerDelta -= 2.5f;
                    stressDelta += 0.3f;
                    break;
                case ActionId.Sleep:
                    stressDelta -= k.StressDecayPerHour * Inv60 * 2.0f;
                    fearDelta -= k.FearDecayPerHour * Inv60 * 0.5f;
                    break;
                case ActionId.Hide:
                    fearDelta -= k.FearDecayPerHour * Inv60 * 0.5f;
                    break;
                case ActionId.Flee:
                    fearDelta -= k.FearDecayPerHour * Inv60 * 0.25f;
                    stressDelta += 0.1f;
                    break;
                case ActionId.Socialize:
                    stressDelta -= k.StressDecayPerHour * Inv60 * 1.5f;
                    despairDelta -= 0.05f;
                    break;
                case ActionId.Work:
                    hungerDelta += k.HungerPerHour * Inv60 * 0.25f;
                    thirstDelta += k.ThirstPerHour * Inv60 * 0.25f;
                    break;
            }

            c.Hunger = SimMath.Clamp(c.Hunger + hungerDelta, 0f, 100f);
            c.Thirst = SimMath.Clamp(c.Thirst + thirstDelta, 0f, 100f);
            c.Fear = SimMath.Clamp(c.Fear + fearDelta, 0f, 100f);
            c.Stress = SimMath.Clamp(c.Stress + stressDelta, 0f, 100f);

            if (c.Stress > 80f || c.Fear > 80f || c.Hunger >= 95f || c.Thirst >= 95f)
            {
                despairDelta = 0.05f;
            }
            c.Despair = SimMath.Clamp(c.Despair + despairDelta, 0f, 100f);

            if (c.Hunger >= 100f || c.Thirst >= 100f)
            {
                c.DeprivedTicks++;
                if (c.DeprivedTicks >= k.StarveTicks)
                {
                    c.Life = (byte)LifeState.Dead;
                }
            }
            else if (c.DeprivedTicks > 0)
            {
                c.DeprivedTicks -= 2;
                if (c.DeprivedTicks < 0)
                {
                    c.DeprivedTicks = 0;
                }
            }
        }
    }
}
