using CreatureGame.Battle;
using NUnit.Framework;

namespace CreatureGame.Tests
{
    public class ComplianceTests
    {
        static readonly ComplianceSettings Settings = new();

        static ComplianceInput Average(float complexity = 0.1f) => new()
        {
            Obedience = 50f,
            Loyalty = 50f,
            Stress = 0f,
            Mastery = 0f,
            Complexity = complexity,
            HpFraction = 1f,
        };

        static float Chance(ComplianceInput input) => ComplianceCalculator.Chance(input, Settings);

        static readonly FeedbackSettings FeedbackRules = new();

        static float Change(CommandOutcome outcome, Feedback kind, float secondsSince = 0.5f) =>
            ComplianceCalculator.FeedbackChange(outcome, kind, secondsSince, FeedbackRules);

        [Test]
        public void PraisingObedience_Adds1_ScoldingRebellion_Adds2()
        {
            Assert.AreEqual(1f, Change(CommandOutcome.Obeyed, Feedback.Praise));
            Assert.AreEqual(2f, Change(CommandOutcome.Rebelled, Feedback.Scold));
        }

        [Test]
        public void BackwardsFeedback_Costs1()
        {
            Assert.AreEqual(-1f, Change(CommandOutcome.Obeyed, Feedback.Scold));
            Assert.AreEqual(-1f, Change(CommandOutcome.Rebelled, Feedback.Praise));
        }

        [Test]
        public void Feedback_OutsideTheWindowOrOnAnIgnoredCommand_DoesNothing()
        {
            Assert.AreEqual(0f, Change(CommandOutcome.Obeyed, Feedback.Praise, secondsSince: 1.01f));
            Assert.AreEqual(0f, Change(CommandOutcome.Rebelled, Feedback.Praise, secondsSince: 2f));
            Assert.AreEqual(0f, Change(CommandOutcome.Ignored, Feedback.Praise));
            Assert.AreEqual(0f, Change(CommandOutcome.Ignored, Feedback.Scold));
            Assert.AreEqual(1f, Change(CommandOutcome.Obeyed, Feedback.Praise, secondsSince: 1f), "1 s is still inside");
        }

        [Test]
        public void RebelChance_FallsWithObedienceAndWithLoyalty()
        {
            float wild = ComplianceCalculator.RebelChance(0f, 0f, Settings);
            float obedient = ComplianceCalculator.RebelChance(80f, 0f, Settings);
            float loyal = ComplianceCalculator.RebelChance(0f, 80f, Settings);

            Assert.Less(obedient, wild);
            Assert.Less(loyal, wild);
            Assert.AreEqual(0f, ComplianceCalculator.RebelChance(100f, 100f, Settings), "a devoted creature never rebels");
        }

        [Test]
        public void HigherObedience_RaisesChance()
        {
            var low = Average(); low.Obedience = 20f;
            var high = Average(); high.Obedience = 80f;

            Assert.Greater(Chance(high), Chance(low));
        }

        [Test]
        public void Stress_LowersChance()
        {
            var stressed = Average(); stressed.Stress = 80f;

            Assert.Less(Chance(stressed), Chance(Average()));
        }

        [Test]
        public void Complexity_LowersChance()
        {
            Assert.Less(Chance(Average(0.9f)), Chance(Average(0.1f)));
        }

        [Test]
        public void Loyalty_OnlyHelpsUnderDuress()
        {
            var healthy = Average(); healthy.Loyalty = 100f;
            var healthyLowLoyalty = Average(); healthyLowLoyalty.Loyalty = 0f;
            var hurt = Average(); hurt.Loyalty = 100f; hurt.HpFraction = 0.1f;
            var hurtLowLoyalty = Average(); hurtLowLoyalty.Loyalty = 0f; hurtLowLoyalty.HpFraction = 0.1f;

            Assert.AreEqual(Chance(healthyLowLoyalty), Chance(healthy), 1e-6f);
            Assert.Greater(Chance(hurt), Chance(hurtLowLoyalty));
        }

        [Test]
        public void Mastery_RaisesChance()
        {
            var practiced = Average(); practiced.Mastery = 100f;

            Assert.Greater(Chance(practiced), Chance(Average()));
        }

        [Test]
        public void Chance_IsClampedToSettings()
        {
            var worst = new ComplianceInput { Stress = 100f, Complexity = 1f, HpFraction = 1f };
            var best = new ComplianceInput { Obedience = 100f, Loyalty = 100f, Mastery = 100f, HpFraction = 0f };

            Assert.AreEqual(Settings.minChance, Chance(worst), 1e-6f);
            Assert.AreEqual(Settings.maxChance, Chance(best), 1e-6f);
        }
    }

    public class CommandCooldownTests
    {
        [Test]
        public void Command_IsBlockedUntilItsCooldownEnds()
        {
            var cooldowns = new CommandCooldowns();
            cooldowns.Trigger("attack", 1f, now: 10f);

            Assert.IsFalse(cooldowns.IsReady("attack", 10.5f));
            Assert.IsTrue(cooldowns.IsReady("attack", 11f));
        }

        [Test]
        public void GlobalLockout_BlocksOtherCommandsBriefly()
        {
            var cooldowns = new CommandCooldowns { GlobalLockout = 0.5f };
            cooldowns.Trigger("attack", 1f, now: 10f);

            Assert.IsFalse(cooldowns.IsReady("guard", 10.2f));
            Assert.IsTrue(cooldowns.IsReady("guard", 10.5f));
            Assert.AreEqual(0.5f, cooldowns.Remaining("attack", 10.5f), 1e-5f);
        }
    }

    public class CommandMeterTests
    {
        [Test]
        public void Meter_FillsThenSpendsOnce()
        {
            var meter = new CommandMeter();

            for (int i = 0; i < meter.CommandsToFill - 1; i++)
                meter.RegisterCommand();
            Assert.IsFalse(meter.TrySpend());

            meter.RegisterCommand();
            meter.RegisterCommand(); // overfilling stays at full
            Assert.IsTrue(meter.IsFull);
            Assert.IsTrue(meter.TrySpend());
            Assert.AreEqual(0f, meter.Fill);
            Assert.IsFalse(meter.TrySpend());
        }
    }
}
