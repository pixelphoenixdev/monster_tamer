using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CreatureGame.Battle;
using CreatureGame.Creatures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CreatureGame.Tests
{
    public class BattleTests
    {
        readonly List<Object> spawned = new();
        SkillDefinition basic, quick, strong, light;

        [SetUp]
        public void SetUp()
        {
            Application.runInBackground = true; // the editor throttles unfocused play mode
            Random.InitState(1234);

            basic = Skill("Basic", power: 20f, cost: 0f, cast: 0.1f);
            quick = Skill("Quick", power: 30f, cost: 10f, cast: 0.05f);
            strong = Skill("Strong", power: 90f, cost: 40f, cast: 1.2f);
            light = Skill("Light", power: 35f, cost: 5f, cast: 0.6f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in spawned)
                if (obj != null)
                    Object.DestroyImmediate(obj);
            spawned.Clear();
        }

        // --- Acting on its own -------------------------------------------------------------

        [UnityTest]
        public IEnumerator OnItsOwn_CreatureApproachesAndDamagesEnemy()
        {
            var creature = Spawn(Team.Player, new Vector2(-2f, 0f));
            var enemy = Spawn(Team.Enemy, new Vector2(2f, 0f));
            enemy.Stats.Set(StatId.Attack, 0f);

            yield return new WaitForSeconds(3f);

            Assert.Less(enemy.CurrentHP, enemy.MaxHP);
            Assert.AreEqual(creature.MaxHP, creature.CurrentHP);
        }

        [UnityTest]
        public IEnumerator ThePlayersCreature_DoesNotAttack_UntilCommanded()
        {
            var creature = Spawn(Team.Player, new Vector2(-2f, 0f));
            var enemy = Spawn(Team.Enemy, new Vector2(2f, 0f), withBrain: false);
            var commander = Commander(creature);
            Force(commander, CommandOutcome.Obeyed);
            var brain = creature.GetComponent<CombatBrain>();
            Assert.IsTrue(brain.WaitsForOrders, "the commander's creature waits for orders");

            yield return new WaitForSeconds(3f);

            Assert.AreEqual(enemy.MaxHP, enemy.CurrentHP, "no attacks of its own");
            Assert.AreEqual("Waiting for orders", brain.Activity);

            Assert.IsTrue(commander.TryIssue(Attack(SkillCriterion.Preference)));
            float until = Time.time + 4f;
            while (enemy.CurrentHP >= enemy.MaxHP && Time.time < until)
                yield return null;

            Assert.Less(enemy.CurrentHP, enemy.MaxHP, "it attacks once told to");
        }

        [UnityTest]
        public IEnumerator OnItsOwn_CreatureFleesWhenHurt()
        {
            var creature = Spawn(Team.Player, new Vector2(-1f, 0f), fleeHpFraction: 0.25f);
            Spawn(Team.Enemy, new Vector2(1f, 0f));

            creature.TakeDamage(creature.MaxHP * 0.8f);
            yield return null;

            Assert.AreEqual("Fleeing", creature.GetComponent<CombatBrain>().Activity);
        }

        [UnityTest]
        public IEnumerator OnItsOwn_AfterAttacking_ItCirclesAtADistance()
        {
            var creature = Spawn(Team.Player, new Vector2(-1.5f, 0f));
            var enemy = Spawn(Team.Enemy, new Vector2(1.5f, 0f), withBrain: false);
            var brain = creature.GetComponent<CombatBrain>();

            float until = Time.time + 3f;
            while (!brain.IsCircling && Time.time < until)
                yield return null;
            Assert.IsTrue(brain.IsCircling, "backs off once its attack has played out");
            Assert.Less(enemy.CurrentHP, enemy.MaxHP, "it did attack first");

            float farthest = 0f;
            until = Time.time + 5f;
            while (brain.IsCircling && Time.time < until)
            {
                farthest = Mathf.Max(farthest, Vector2.Distance(creature.Position, enemy.Position));
                yield return null;
            }
            Assert.Greater(farthest, basic.Range + 0.3f, "keeps out of reach while circling");
        }

        [Test]
        public void CirclingLasts_Longer_TheLessStaminaIsLeft()
        {
            var brain = Spawn(Team.Player, Vector2.zero).GetComponent<CombatBrain>();
            Assert.Greater(brain.CircleSecondsFor(0f), brain.CircleSecondsFor(0.5f));
            Assert.Greater(brain.CircleSecondsFor(0.5f), brain.CircleSecondsFor(1f));
        }

        // --- Tactical commands -------------------------------------------------------------

        [UnityTest]
        public IEnumerator GuardOrder_CutsDamageTaken()
        {
            var creature = Spawn(Team.Player, new Vector2(-1f, 0f));
            Spawn(Team.Enemy, new Vector2(4f, 0f)).Stats.Set(StatId.Attack, 0f);

            creature.GetComponent<CombatBrain>().Obey(Tactical(TacticalAction.Guard));
            yield return null;

            Assert.IsTrue(creature.IsGuarding);
            creature.TakeDamage(10f);
            Assert.AreEqual(creature.MaxHP - 3f, creature.CurrentHP, 1e-3f);
        }

        [UnityTest]
        public IEnumerator RetreatOrder_OpensDistanceFromEnemy()
        {
            var creature = Spawn(Team.Player, Vector2.zero);
            var enemy = Spawn(Team.Enemy, new Vector2(1.2f, 0f));
            enemy.Stats.Set(StatId.Attack, 0f);
            enemy.Stats.Set(StatId.Speed, 0f); // slower than the creature
            float startDistance = Vector2.Distance(creature.Position, enemy.Position);

            creature.GetComponent<CombatBrain>().Obey(Tactical(TacticalAction.Retreat, duration: 2f));
            yield return new WaitForSeconds(1.5f);

            Assert.Greater(Vector2.Distance(creature.Position, enemy.Position), startDistance + 0.5f);
        }

        [UnityTest]
        public IEnumerator OrderExpires_AndCreatureReturnsToOwnPriorities()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            Spawn(Team.Enemy, new Vector2(3f, 0f)).Stats.Set(StatId.Attack, 0f);
            var brain = creature.GetComponent<CombatBrain>();

            brain.Obey(Tactical(TacticalAction.Guard, duration: 0.3f));
            yield return null;
            Assert.IsTrue(brain.HasOrder);

            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(brain.HasOrder);
            Assert.IsFalse(creature.IsGuarding);
        }

        [UnityTest]
        public IEnumerator HeldGuard_OutlastsItsDuration_UntilTheNextCommand()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            Spawn(Team.Enemy, new Vector2(3f, 0f)).Stats.Set(StatId.Attack, 0f);
            var brain = creature.GetComponent<CombatBrain>();
            var commander = Commander(creature);
            JsonUtility.FromJsonOverwrite("{\"compliance\":{\"minChance\":1,\"maxChance\":1}}", commander); // always obeys

            Assert.IsTrue(commander.TryIssue(Tactical(TacticalAction.Guard, duration: 0.2f, hold: true)));
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(brain.HasOrder, "still guarding well past its duration");
            Assert.IsTrue(creature.IsGuarding);

            Assert.IsTrue(commander.TryIssue(Attack(SkillCriterion.Preference)));
            Assert.AreEqual(CommandKind.Attack, brain.CurrentOrder.Kind, "the new command replaced it");
            yield return null;
            Assert.IsFalse(creature.IsGuarding);
        }

        [UnityTest]
        public IEnumerator HeldGuard_IsReleased_EvenByAnIgnoredCommand()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            Spawn(Team.Enemy, new Vector2(3f, 0f)).Stats.Set(StatId.Attack, 0f);
            var brain = creature.GetComponent<CombatBrain>();
            var commander = Commander(creature);
            JsonUtility.FromJsonOverwrite("{\"compliance\":{\"minChance\":0,\"maxChance\":0,\"rebelBaseChance\":0}}", commander); // always ignores

            brain.Obey(Tactical(TacticalAction.Guard, hold: true));
            yield return null;
            Assert.IsTrue(brain.OrderIsHeld);

            Assert.IsTrue(commander.TryIssue(Attack(SkillCriterion.Preference)));
            Assert.IsFalse(brain.HasOrder, "back on its own priorities");
        }

        // --- Battle items -------------------------------------------------------------------

        [Test]
        public void Rock_Deals15PercentOfTheEnemysMaxHp()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            var enemy = Spawn(Team.Enemy, new Vector2(3f, 0f));
            enemy.TakeDamage(enemy.MaxHP * 0.5f); // proportion is of max HP, not what's left

            Assert.IsTrue(BattleItems.TryApply(Item(Base.BattleItemEffect.Damage, 0.15f), enemy, out _));

            Assert.AreEqual(enemy.MaxHP * 0.35f, enemy.CurrentHP, 1e-3f);
            Assert.AreEqual(creature.MaxHP, creature.CurrentHP, "only the one it hit");
        }

        [Test]
        public void Rock_HurtsYourOwnCreatureToo()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));

            Assert.IsTrue(BattleItems.TryApply(Item(Base.BattleItemEffect.Damage, 0.15f), creature, out _));

            Assert.AreEqual(creature.MaxHP * 0.85f, creature.CurrentHP, 1e-3f);
        }

        [Test]
        public void Potion_Heals_UpToMax_AndDoesNothingAtFullHealth()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            var potion = Item(Base.BattleItemEffect.Heal, 0.5f);

            Assert.IsFalse(BattleItems.TryApply(potion, creature, out _), "nothing to heal");

            creature.TakeDamage(creature.MaxHP * 0.3f);
            Assert.IsTrue(BattleItems.TryApply(potion, creature, out _));
            Assert.AreEqual(creature.MaxHP, creature.CurrentHP, 1e-3f, "capped at max");
        }

        [Test]
        public void Potion_HealsTheEnemyIfItHitsThem()
        {
            var enemy = Spawn(Team.Enemy, new Vector2(3f, 0f));
            enemy.TakeDamage(enemy.MaxHP * 0.5f);

            Assert.IsTrue(BattleItems.TryApply(Item(Base.BattleItemEffect.Heal, 0.25f), enemy, out _));

            Assert.AreEqual(enemy.MaxHP * 0.75f, enemy.CurrentHP, 1e-3f);
        }

        [Test]
        public void Potion_CantRaiseAFallenCreature()
        {
            var creature = Spawn(Team.Player, new Vector2(-3f, 0f));
            creature.TakeDamage(creature.MaxHP * 2f);

            Assert.IsFalse(BattleItems.TryApply(Item(Base.BattleItemEffect.Heal, 0.5f), creature, out _));
            Assert.IsTrue(creature.IsDead);
        }

        [UnityTest]
        public IEnumerator ThrownItem_HitsTheFirstCreatureInItsPath()
        {
            var near = Spawn(Team.Player, new Vector2(0f, 0f), withBrain: false);
            var far = Spawn(Team.Enemy, new Vector2(3f, 0f), withBrain: false);
            Combatant struck = null;
            bool missed = false;

            ThrownItem.Launch(new Vector2(-3f, 0f), Vector2.right, Color.white, c => struck = c, () => missed = true);
            yield return new WaitForSeconds(0.6f);

            Assert.AreSame(near, struck, "your own creature is in the way");
            Assert.IsFalse(missed);
            Assert.IsNotNull(far);
        }

        [UnityTest]
        public IEnumerator ThrownItem_ThatHitsNothing_Misses()
        {
            Spawn(Team.Enemy, new Vector2(3f, 0f), withBrain: false);
            Combatant struck = null;
            bool missed = false;

            ThrownItem.Launch(new Vector2(-3f, 0f), Vector2.up, Color.white, c => struck = c, () => missed = true);
            yield return new WaitForSeconds(2.8f);

            Assert.IsNull(struck);
            Assert.IsTrue(missed);
        }

        Base.BattleItemDefinition Item(Base.BattleItemEffect effect, float fraction)
        {
            var item = ScriptableObject.CreateInstance<Base.BattleItemDefinition>();
            spawned.Add(item);
            item.name = effect.ToString();
            item.Init(effect, fraction);
            return item;
        }

        // --- Skills, Stamina & elements ----------------------------------------------------

        [UnityTest]
        public IEnumerator Skill_LandsAfterCastTime_WithElementalDamage()
        {
            var fire = Element("Fire");
            var plant = Element("Plant");
            var chart = ScriptableObject.CreateInstance<ElementChart>();
            spawned.Add(chart);
            chart.SetMultiplier(fire, plant, 2f);
            chart.SameElementBonus = 1.25f;

            var attacker = Spawn(Team.Player, Vector2.zero, withBrain: false);
            var target = Spawn(Team.Enemy, new Vector2(1f, 0f), withBrain: false);
            attacker.Affinity = fire;
            attacker.ElementChart = chart;
            target.Affinity = plant;
            var ember = Skill("Ember", power: 40f, cost: 6f, cast: 0.4f, element: fire);

            Assert.IsTrue(attacker.TryUseSkill(ember, target));
            Assert.AreEqual(target.MaxHP, target.CurrentHP, "no damage before the cast finishes");
            Assert.AreEqual(attacker.MaxStamina - 6f, attacker.CurrentStamina, 0.5f, "stamina is paid up front");
            Assert.IsTrue(attacker.IsBusy);

            yield return new WaitForSeconds(0.4f * attacker.ActionTimeScale + 0.1f);

            // Attack 10 x power 40/60 x Defense 100/110 x effective 2 x same element 1.25
            float expected = 10f * 40f / 60f * 100f / 110f * 2f * 1.25f;
            Assert.AreEqual(target.MaxHP - expected, target.CurrentHP, 1e-3f);
        }

        [UnityTest]
        public IEnumerator ProjectileSkill_LandsWhenTheShotArrives()
        {
            var attacker = Spawn(Team.Player, Vector2.zero, withBrain: false);
            var target = Spawn(Team.Enemy, new Vector2(5f, 0f), withBrain: false);
            var shot = Skill("Shot", power: 20f, cost: 0f, cast: 0f, range: 6f);
            shot.InitDelivery(SkillDelivery.Projectile, projectileSpeed: 5f);

            Assert.IsTrue(attacker.TryUseSkill(shot, target));
            yield return null;
            Assert.AreEqual(target.MaxHP, target.CurrentHP, "still in flight");

            // About 4.6 units to cover at 5 per second.
            yield return new WaitForSeconds(1.2f);
            Assert.Less(target.CurrentHP, target.MaxHP, "the shot landed");
        }

        [UnityTest]
        public IEnumerator Skill_CannotBeUsedOnCooldownOrWithoutStamina()
        {
            var attacker = Spawn(Team.Player, Vector2.zero, withBrain: false);
            var target = Spawn(Team.Enemy, new Vector2(1f, 0f), withBrain: false);
            var instant = Skill("Instant", power: 10f, cost: 0f, cast: 0f, recovery: 0f, cooldown: 5f);
            var pricey = Skill("Pricey", power: 10f, cost: 500f, cast: 0f);

            Assert.IsFalse(attacker.CanUse(pricey));
            Assert.IsTrue(attacker.TryUseSkill(instant, target));
            yield return null;
            Assert.IsFalse(attacker.CanUse(instant));
            Assert.IsFalse(attacker.TryUseSkill(instant, target));
        }

        [UnityTest]
        public IEnumerator Stamina_RegeneratesAndIsCappedByFatigueHook()
        {
            var attacker = Spawn(Team.Player, Vector2.zero, withBrain: false);
            var target = Spawn(Team.Enemy, new Vector2(1f, 0f), withBrain: false);
            var costly = Skill("Costly", power: 10f, cost: 50f, cast: 0f, recovery: 0f);

            attacker.TryUseSkill(costly, target);
            float afterUse = attacker.CurrentStamina;
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(attacker.CurrentStamina, afterUse);

            attacker.StaminaCapFraction = 0.5f;
            Assert.AreEqual(attacker.Stats.Get(StatId.Stamina) * 0.5f, attacker.MaxStamina, 1e-3f);
            Assert.LessOrEqual(attacker.CurrentStamina, attacker.MaxStamina);
        }

        [UnityTest]
        public IEnumerator StaminaRegenMultiplier_SpeedsUpRegen()
        {
            var plain = Spawn(Team.Player, new Vector2(-3f, 0f), withBrain: false);
            var rested = Spawn(Team.Player, new Vector2(3f, 0f), withBrain: false);
            var plainTarget = Spawn(Team.Enemy, new Vector2(-2f, 0f), withBrain: false);
            var restedTarget = Spawn(Team.Enemy, new Vector2(4f, 0f), withBrain: false);
            var costly = Skill("Costly", power: 0f, cost: 50f, cast: 0f, recovery: 0f);
            rested.StaminaRegenMultiplier = 1.5f;

            Assert.IsTrue(plain.TryUseSkill(costly, plainTarget));
            Assert.IsTrue(rested.TryUseSkill(costly, restedTarget));
            float plainStart = plain.CurrentStamina, restedStart = rested.CurrentStamina;
            yield return new WaitForSeconds(0.5f);

            float plainGain = plain.CurrentStamina - plainStart;
            float restedGain = rested.CurrentStamina - restedStart;
            Assert.Greater(plainGain, 0f);
            Assert.AreEqual(1.5f, restedGain / plainGain, 0.05f);
        }

        // --- Interpreting attack commands --------------------------------------------------

        [Test]
        public void SharpCreature_PicksTheSkillEachAttackCommandAsksFor()
        {
            var creature = Spawn(Team.Player, Vector2.zero, skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Intelligence, 100f);
            var brain = creature.GetComponent<CombatBrain>();

            Assert.AreSame(quick, brain.Obey(Attack(SkillCriterion.FastestCast)).Chosen);
            Assert.AreSame(strong, brain.Obey(Attack(SkillCriterion.HighestPower)).Chosen);
            Assert.AreSame(light, brain.Obey(Attack(SkillCriterion.LowestCost)).Chosen);
        }

        [Test]
        public void DimCreature_SometimesPicksALooseMatch()
        {
            var creature = Spawn(Team.Player, Vector2.zero, skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Intelligence, 0f);
            var brain = creature.GetComponent<CombatBrain>();
            var attackStrong = Attack(SkillCriterion.HighestPower);

            int loose = 0;
            for (int i = 0; i < 200; i++)
            {
                var choice = brain.Obey(attackStrong);
                Assert.AreSame(strong, choice.Best);
                if (!choice.Matched)
                    loose++;
            }

            Assert.Greater(loose, 40);
            Assert.Less(loose, 160);
        }

        [UnityTest]
        public IEnumerator AttackCommand_WithNothingAffordable_FallsBackToBasicAttack()
        {
            var creature = Spawn(Team.Player, Vector2.zero, skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Stamina, 0f);
            yield return null; // current stamina settles to the new maximum

            var choice = creature.GetComponent<CombatBrain>().Obey(Attack(SkillCriterion.HighestPower));

            Assert.IsTrue(choice.IsFallback);
            Assert.AreSame(basic, choice.Chosen);
        }

        [UnityTest]
        public IEnumerator ObeyedAttackCommand_CastsTheChosenSkillOnTheEnemy()
        {
            var creature = Spawn(Team.Player, new Vector2(-2f, 0f), skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Intelligence, 100f);
            var enemy = Spawn(Team.Enemy, new Vector2(2f, 0f), withBrain: false);
            var brain = creature.GetComponent<CombatBrain>();

            brain.Obey(Attack(SkillCriterion.HighestPower, duration: 5f));

            float timeout = Time.time + 4f;
            while (creature.CastingSkill != strong && Time.time < timeout)
                yield return null;

            Assert.AreSame(strong, creature.CastingSkill, "closes in and starts the strong skill");
            Assert.IsFalse(brain.HasOrder, "the order is used up once the skill starts");
            Assert.AreEqual(enemy.MaxHP, enemy.CurrentHP);
        }

        // --- Commander ---------------------------------------------------------------------

        [Test]
        public void FullMeter_GuaranteedMove_UsesTheExactSkill_EvenWithTerribleStats()
        {
            var creature = Spawn(Team.Player, Vector2.zero, skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Obedience, 0f);
            creature.Stats.Set(StatId.Intelligence, 0f);
            creature.Stats.Set(StatId.Stress, 100f);
            var commander = Commander(creature);
            var guard = Tactical(TacticalAction.Guard);
            var results = new List<CommandResult>();
            commander.CommandResolved += results.Add;

            for (int i = 0; i < commander.Meter.CommandsToFill; i++)
                commander.TryIssue(guard);
            Assert.IsTrue(commander.Meter.IsFull);

            Assert.IsTrue(commander.TryGuaranteedSkill(1));

            var last = results[^1];
            Assert.IsTrue(last.Guaranteed);
            Assert.AreSame(strong, last.Choice.Chosen);
            Assert.AreSame(strong, creature.GetComponent<CombatBrain>().OrderSkill);
            Assert.AreEqual(0, commander.Meter.Charge);
        }

        [UnityTest]
        public IEnumerator GuaranteedMove_KeepsTheMeter_WhenSkillIsUnaffordable()
        {
            var creature = Spawn(Team.Player, Vector2.zero, skills: new[] { quick, strong, light });
            creature.Stats.Set(StatId.Stamina, 0f);
            yield return null;
            var commander = Commander(creature);
            var guard = Tactical(TacticalAction.Guard);
            for (int i = 0; i < commander.Meter.CommandsToFill; i++)
                commander.TryIssue(guard);

            Assert.IsFalse(commander.TryGuaranteedSkill(1));
            Assert.IsTrue(commander.Meter.IsFull);
        }

        [Test]
        public void ObservedComplianceRate_MatchesComputedChance()
        {
            // Project plan §9 example: repeat a command at Obedience 30 and check the obey rate.
            var creature = Spawn(Team.Player, Vector2.zero);
            creature.Stats.Set(StatId.Obedience, 30f);
            var commander = Commander(creature);
            JsonUtility.FromJsonOverwrite("{\"masteryGainOnObey\":0}", commander); // keep the chance constant
            var attack = Attack(SkillCriterion.Preference);
            float expected = commander.ChanceFor(attack);

            const int attempts = 1000;
            int obeyed = 0;
            commander.CommandResolved += r => { if (r.Obeyed) obeyed++; };
            for (int i = 0; i < attempts; i++)
                commander.TryIssue(attack);

            Assert.AreEqual(expected, obeyed / (float)attempts, 0.05f);
        }

        [Test]
        public void Cooldown_BlocksRepeatCommand()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            var attack = Attack(SkillCriterion.Preference, cooldown: 5f);

            Assert.IsTrue(commander.TryIssue(attack));
            Assert.IsFalse(commander.TryIssue(attack));
        }

        [Test]
        public void Commander_AddsTheBattleHud()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));

            Assert.IsNotNull(commander.GetComponent<BattleHud>());
        }

        [Test]
        public void AnObeyedCommand_OpensThePraiseWindow_UntilItIsJudged()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            JsonUtility.FromJsonOverwrite("{\"compliance\":{\"minChance\":1,\"maxChance\":1}}", commander); // always obeys
            Assert.IsFalse(commander.CanJudge, "nothing to judge before any command");

            commander.TryIssue(Attack(SkillCriterion.Preference));

            Assert.IsTrue(commander.CanJudge);
            Assert.AreEqual(CommandOutcome.Obeyed, commander.JudgeableOutcome, "the HUD shows a check");
            Assert.Greater(commander.JudgeWindowLeft, 0.9f);

            commander.Give(Feedback.Praise);

            Assert.IsFalse(commander.CanJudge, "the mark goes once it's been praised");
            Assert.AreEqual(0f, commander.JudgeWindowLeft);
        }

        [Test]
        public void AnIgnoredCommand_LeavesNothingToJudge()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            JsonUtility.FromJsonOverwrite(
                "{\"compliance\":{\"minChance\":0,\"maxChance\":0,\"baseChance\":0,\"rebelBaseChance\":0}}", commander); // never obeys, never rebels

            commander.TryIssue(Attack(SkillCriterion.Preference));

            Assert.IsFalse(commander.CanJudge, "an ignore can't be praised or scolded, so no check or red cross");
        }

        // --- Action points -------------------------------------------------------------------

        [TestCase(CommandOutcome.Obeyed, 2f, 3f, TestName = "ActionPoints: obeying an attack spends its 2 points")]
        [TestCase(CommandOutcome.Rebelled, 3f, 3.5f, TestName = "ActionPoints: rebelling spends half (1.5 of 3)")]
        [TestCase(CommandOutcome.Ignored, 2f, 5f, TestName = "ActionPoints: ignoring spends nothing")]
        public void ActionPoints_AreSpentByOutcome(CommandOutcome outcome, float cost, float left)
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            commander.BindWithoutKey(Costing(0f, CommandKind.Tactical)); // something to rebel into
            Force(commander, outcome);
            commander.ActionPoints.Set(5f);
            var issued = Costing(cost);

            Assert.IsTrue(commander.TryIssue(issued));

            Assert.AreEqual(left, commander.ActionPoints.Current, 1e-3f);
        }

        [Test]
        public void ActionPoints_ACommandCostingMoreThanTheBar_CannotBeIssued()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            Force(commander, CommandOutcome.Obeyed);
            commander.ActionPoints.Set(1.5f);
            var attack = Costing(2f);
            int resolved = 0;
            commander.CommandResolved += _ => resolved++;

            Assert.IsFalse(commander.CanAfford(attack));
            Assert.IsFalse(commander.TryIssue(attack));
            Assert.AreEqual(0, resolved, "no roll, no cooldown, no meter");
            Assert.AreEqual(1.5f, commander.ActionPoints.Current, 1e-3f);

            commander.ActionPoints.Set(2f);
            Assert.IsTrue(commander.TryIssue(attack), "exactly enough is enough");
        }

        [Test]
        public void ActionPoints_EvenAFreeCommand_NeedsOneFullPoint()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            Force(commander, CommandOutcome.Obeyed);
            var flee = Command(CommandKind.Tactical, SkillCriterion.Preference, TacticalAction.Retreat, 1.5f, 0f, cost: 0f);

            commander.ActionPoints.Set(0.9f);
            Assert.IsFalse(commander.TryIssue(flee));

            commander.ActionPoints.Set(1f);
            Assert.IsTrue(commander.TryIssue(flee));
            Assert.AreEqual(1f, commander.ActionPoints.Current, 1e-3f, "and it costs nothing");
        }

        [Test]
        public void ActionPoints_RefillOverTime_UpToTheMax()
        {
            var points = new ActionPoints();
            points.Set(0f);
            float rate = points.RefillRate(0f);

            points.Tick(1f, 0f);
            Assert.AreEqual(rate, points.Current, 1e-4f);

            points.Tick(1000f, 1f);
            Assert.AreEqual(points.Max, points.Current, 1e-4f);
        }

        [Test]
        public void Cheer_CostsAPoint_AndRefills25PercentFaster_For5Seconds()
        {
            var points = new ActionPoints();
            points.Set(3f);
            float normal = points.RefillRate(0f);

            Assert.IsTrue(points.TryCheer(10f));

            Assert.AreEqual(2f, points.Current, 1e-4f);
            Assert.AreEqual(normal * 1.25f, points.RefillRate(10f), 1e-4f);
            Assert.AreEqual(normal * 1.25f, points.RefillRate(14.9f), 1e-4f);
            Assert.AreEqual(normal, points.RefillRate(15f), 1e-4f, "over after 5 seconds");
        }

        [Test]
        public void Cheer_NeedsAPointOnTheBar()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            commander.ActionPoints.Set(0.5f);

            Assert.IsFalse(commander.TryCheer());
            Assert.IsFalse(commander.ActionPoints.IsCheered(Time.time));

            commander.ActionPoints.Set(1f);
            Assert.IsTrue(commander.TryCheer());
            Assert.IsTrue(commander.ActionPoints.IsCheered(Time.time));
            Assert.AreEqual(0f, commander.ActionPoints.Current, 1e-3f);
        }

        [Test]
        public void AnAlwaysKnownCommand_IsAvailable_ThoughNeverTaught()
        {
            var commander = Commander(Spawn(Team.Player, Vector2.zero));
            var come = Command(CommandKind.Tactical, SkillCriterion.Preference, TacticalAction.Come, 5f, 0f);
            JsonUtility.FromJsonOverwrite("{\"alwaysKnown\":true}", come);

            commander.SetAvailableCommands(new CommandDefinition[0]);

            Assert.IsTrue(commander.IsAvailable(come));
        }

        [UnityTest]
        public IEnumerator Come_RunsToTheSpotInFrontOfTheTrainer()
        {
            var trainer = BattleTrainer.Create();
            spawned.Add(trainer.gameObject);
            var creature = Spawn(Team.Player, new Vector2(4f, 3f));
            var commander = Commander(creature);
            Force(commander, CommandOutcome.Obeyed);
            var come = Command(CommandKind.Tactical, SkillCriterion.Preference, TacticalAction.Come, 5f, 0f);
            var brain = creature.GetComponent<CombatBrain>();
            yield return null;

            Assert.IsTrue(brain.TryGetComeSpot(out Vector2 spot));
            float before = Vector2.Distance(creature.Position, spot);
            Assert.IsTrue(commander.TryIssue(come));

            yield return new WaitForSeconds(0.6f);

            brain.TryGetComeSpot(out spot);
            Assert.Less(Vector2.Distance(creature.Position, spot), before - 0.5f, "it heads for the trainer");
            StringAssert.Contains("ordered", brain.Activity);
        }

        // --- Helpers -----------------------------------------------------------------------

        Combatant Spawn(Team team, Vector2 position, float fleeHpFraction = 0f, bool withBrain = true, SkillDefinition[] skills = null)
        {
            var go = new GameObject(team.ToString());
            spawned.Add(go);
            go.transform.position = position;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;

            var combatant = go.AddComponent<Combatant>();
            JsonUtility.FromJsonOverwrite($"{{\"team\":{(int)team}}}", combatant);
            combatant.SetLoadout(basic, skills ?? new SkillDefinition[0]);

            if (withBrain)
            {
                var brain = go.AddComponent<CombatBrain>();
                JsonUtility.FromJsonOverwrite($"{{\"fleeHpFraction\":{Json(fleeHpFraction)}}}", brain);
            }
            return combatant;
        }

        BattleCommander Commander(Combatant creature)
        {
            var go = new GameObject("Commander");
            spawned.Add(go);
            var commander = go.AddComponent<BattleCommander>();
            commander.SetCreature(creature);
            JsonUtility.FromJsonOverwrite("{\"globalLockoutSeconds\":0}", commander);
            return commander;
        }

        SkillDefinition Skill(string name, float power, float cost, float cast, float recovery = 0.3f, float range = 1.5f, float cooldown = 0f, ElementDefinition element = null)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            spawned.Add(skill);
            skill.name = name;
            skill.Init(element, power, cost, cast, recovery, range, cooldown);
            return skill;
        }

        ElementDefinition Element(string name)
        {
            var element = ScriptableObject.CreateInstance<ElementDefinition>();
            spawned.Add(element);
            element.name = name;
            return element;
        }

        CommandDefinition Attack(SkillCriterion criterion, float duration = 3f, float cooldown = 0f) =>
            Command(CommandKind.Attack, criterion, TacticalAction.Guard, duration, cooldown);

        CommandDefinition Tactical(TacticalAction tactic, float duration = 2f, bool hold = false) =>
            Command(CommandKind.Tactical, SkillCriterion.Preference, tactic, duration, 0f, hold);

        /// <param name="cost">Action points. Free by default, so older tests can issue command after command; the bar starts with enough for a free one.</param>
        CommandDefinition Command(CommandKind kind, SkillCriterion criterion, TacticalAction tactic, float duration, float cooldown, bool hold = false, float cost = 0f)
        {
            var command = ScriptableObject.CreateInstance<CommandDefinition>();
            spawned.Add(command);
            command.name = $"{kind}-{criterion}-{tactic}";
            command.Init(kind, criterion, tactic, complexity: 0.1f, cooldownSeconds: cooldown, orderDuration: duration, holdUntilNextCommand: hold);
            command.SetActionCost(cost);
            return command;
        }

        CommandDefinition Costing(float cost, CommandKind kind = CommandKind.Attack) =>
            Command(kind, SkillCriterion.Preference, TacticalAction.Guard, 3f, 0f, cost: cost);

        /// <summary>Compliance pinned so every roll goes one way: obeys, rebels or ignores.</summary>
        static void Force(BattleCommander commander, CommandOutcome outcome)
        {
            string json = outcome switch
            {
                CommandOutcome.Obeyed => "{\"compliance\":{\"minChance\":1,\"maxChance\":1}}",
                CommandOutcome.Rebelled => "{\"compliance\":{\"minChance\":0,\"maxChance\":0,\"baseChance\":0,\"rebelBaseChance\":1,\"rebelObedienceWeight\":0,\"rebelLoyaltyWeight\":0}}",
                _ => "{\"compliance\":{\"minChance\":0,\"maxChance\":0,\"baseChance\":0,\"rebelBaseChance\":0}}",
            };
            JsonUtility.FromJsonOverwrite(json, commander);
        }

        static string Json(float value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
