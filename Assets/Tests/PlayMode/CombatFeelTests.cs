using System.Collections;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    public sealed class CombatFeelTests : BreachTestBase
    {
        private const float ShotGap = 0.35f;

        private Actor Enemy(EnemyKind kind)
        {
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                if (Rooms.CurrentRoom.Active(i).Kind == kind)
                {
                    return Rooms.CurrentRoom.Active(i).Actor;
                }
            }

            Assert.Fail("no " + kind + " in this room");
            return null;
        }

        private static Transform Part(Actor actor, string name)
        {
            foreach (Transform child in actor.GetComponentsInChildren<Transform>())
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            Assert.Fail(actor.name + " has no part " + name);
            return null;
        }

        private IEnumerator Fire(Vector3 point)
        {
            Player.LookAtPoint(point);
            yield return null;
            Player.LookAtPoint(point);
            Input.Click();
            yield return Seconds(ShotGap);
        }

        // A flinch can carry a head 30 cm between aiming and firing. Hold for a still target, and count only
        // the rounds that land: a miss says nothing about damage.
        private static IEnumerator Steady(Transform part)
        {
            float limit = Time.realtimeSinceStartup + 1.5f;
            Vector3 last = part.position + Vector3.up;
            while (Vector3.Distance(last, part.position) > 0.01f && Time.realtimeSinceStartup < limit)
            {
                last = part.position;
                yield return null;
            }
        }

        private IEnumerator ShotsToKill(EnemyKind kind, bool head, int expected)
        {
            Actor enemy = Enemy(kind);
            Stage(enemy, 3f);
            // A full cylinder, so a reload is never counted as a shot.
            Weapon.ResetWeapon();
            yield return Seconds(0.4f);
            int landed = 0;
            for (int pulls = 0; enemy.IsAlive && pulls < 14; pulls++)
            {
                Transform part = Part(enemy, head ? "skull" : "chest");
                yield return Steady(part);
                float health = enemy.Health;
                int ammo = Weapon.Ammo;
                yield return Fire(part.position);
                // A long frame slows the gun's clock: the click is kept and goes off a little later.
                float limit = Time.realtimeSinceStartup + 2f;
                while (Weapon.Ammo == ammo && Time.realtimeSinceStartup < limit)
                {
                    yield return null;
                }

                landed += enemy.Health < health || !enemy.IsAlive ? 1 : 0;
            }

            Assert.IsFalse(enemy.IsAlive, kind + " never went down");
            Assert.AreEqual(expected, landed, kind + (head ? " head" : " body") + " shots to kill");
        }

        [UnityTest]
        public IEnumerator BodyShotsToKill_GunmanThree_RunnerTwo_BruiserSix()
        {
            yield return Breach(KeyCode.Q);
            yield return ShotsToKill(EnemyKind.Gunman, false, 3);
            yield return ShotsToKill(EnemyKind.Runner, false, 2);
            yield return ShotsToKill(EnemyKind.Bruiser, false, 6);
        }

        [UnityTest]
        public IEnumerator HeadShotsToKill_GunmanOne_RunnerOne_BruiserThree()
        {
            yield return Breach(KeyCode.Q);
            yield return ShotsToKill(EnemyKind.Gunman, true, 1);
            yield return ShotsToKill(EnemyKind.Runner, true, 1);
            yield return ShotsToKill(EnemyKind.Bruiser, true, 3);
        }

        [UnityTest]
        public IEnumerator HeadOfACrouchingEnemyIsStillAHeadshot()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Gunman);
            Stage(enemy, 3f);
            enemy.Rig.Current = CharacterRig.Pose.Crouch;
            yield return Seconds(0.6f);
            yield return Fire(Part(enemy, "skull").position);
            Assert.IsFalse(enemy.IsAlive, "head shot on a crouching gunman was scored as health " + enemy.Health);
        }

        [UnityTest]
        public IEnumerator KnockedDownEnemyCanStillBeShot()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Gunman);
            Vector3 at = Stage(enemy, 4f);
            enemy.Rig.KnockDown(5f);
            yield return Seconds(0.7f);
            // From the side, so the line of fire never crosses the space the body stood in.
            Player.Teleport(new Vector3(at.x - 3f, 0.05f, Part(enemy, "skull").position.z));
            yield return Seconds(0.1f);
            float before = enemy.Health;
            yield return Fire(Part(enemy, "skull").position);
            Assert.Less(enemy.Health, before, "a shot at a downed body passed through it");
        }

        [UnityTest]
        public IEnumerator ClickDuringTheFireCooldownStillFires()
        {
            yield return Breach(KeyCode.Q);
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 5f, 1f));
            Input.Click();
            yield return Seconds(0.1f);
            Input.Click();
            yield return Seconds(0.4f);
            Assert.AreEqual(Weapon.MagazineSize - 2, Weapon.Ammo, "the second click was dropped");
        }

        [UnityTest]
        public IEnumerator MouseLookAppliesOnTheSameFrame_AndSpeedsAreInRange()
        {
            yield return Breach(KeyCode.Q);
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 1.6f, 10f));
            yield return null;
            float yaw = Player.transform.eulerAngles.y;
            Input.MouseDelta = new Vector2(5f, 0f);
            yield return null;
            Input.MouseDelta = Vector2.zero;
            Assert.AreEqual(10f, Mathf.DeltaAngle(yaw, Player.transform.eulerAngles.y), 0.6f, "mouse look lags");

            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 1.6f, 10f));
            Input.Hold(KeyCode.W);
            yield return Seconds(0.6f);
            Assert.That(Player.Velocity.magnitude, Is.InRange(4f, 4.5f), "walk speed");
            Input.Hold(KeyCode.LeftShift);
            yield return Seconds(0.5f);
            Assert.That(Player.Velocity.magnitude, Is.InRange(6f, 7f), "sprint speed");
        }

        // A kill freezes time for a few frames; a key tapped in those frames must still act.
        private IEnumerator PressInHitStop(KeyCode key)
        {
            Game.Breach.RequestHitStop(0.1f);
            Input.Press(key);
            yield return Seconds(0.25f);
        }

        [UnityTest]
        public IEnumerator PressesDuringHitStopAreNotLost()
        {
            yield return Breach(KeyCode.Q);
            Player.Teleport(Rooms.CurrentRoom.transform.position + new Vector3(0f, 0.05f, -5.5f));
            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 5f, 1f));
            yield return Fire(Player.transform.position + new Vector3(0f, 5f, 1f));
            yield return PressInHitStop(KeyCode.T);
            Assert.IsTrue(Weapon.IsReloading, "reload press lost");

            int kicks = 0;
            System.Action counted = () => kicks++;
            Melee.OnKick += counted;
            yield return PressInHitStop(KeyCode.F);
            Melee.OnKick -= counted;
            Assert.AreEqual(1, kicks, "kick press lost");

            Player.LookAtPoint(Player.transform.position + new Vector3(0f, 1.6f, 10f));
            yield return Seconds(0.2f);
            float floor = Player.transform.position.y;
            yield return PressInHitStop(KeyCode.Space);
            Assert.Greater(Player.transform.position.y, floor + 0.2f, "jump press lost");
        }

        // More non-solid volumes in the line of fire than any fixed small buffer holds.
        [UnityTest]
        public IEnumerator ACrowdedLineOfFireStillHitsTheBody()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Gunman);
            Stage(enemy, 4f);
            yield return Seconds(0.4f);
            Vector3 chest = Part(enemy, "chest").position;
            Vector3 eye = Player.ViewCamera.transform.position;
            var clutter = new GameObject("clutter");
            for (int i = 0; i < 60; i++)
            {
                var volume = new GameObject("trigger");
                volume.transform.SetParent(clutter.transform, false);
                volume.transform.position = Vector3.Lerp(eye, chest, 0.2f + 0.5f * i / 60f);
                var box = volume.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(0.3f, 0.3f, 0.01f);
            }

            float before = enemy.Health;
            yield return Fire(chest);
            Object.Destroy(clutter);
            Assert.Less(enemy.Health, before, "the shot was lost among the volumes in front");
        }

        private static IEnumerator Until(System.Func<bool> done, float seconds, string what)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.IsTrue(done(), what);
        }

        private static void Hit(Actor actor, float amount, DamageSource source, bool head = false)
        {
            actor.ApplyDamage(new DamageInfo(amount, actor.transform.position + Vector3.up * 1.2f,
                Vector3.forward * (source == DamageSource.Bullet ? 3.5f : 10f), source, head));
        }

        // Wake one enemy and leave the rest of the room asleep.
        private EnemyAI Wake(EnemyKind kind, float distance)
        {
            Actor actor = Enemy(kind);
            Stage(actor, distance);
            EnemyAI ai = actor.GetComponent<EnemyAI>();
            ai.Prepare(Player, Health, null);
            ai.Alert(0.05f);
            return ai;
        }

        [UnityTest]
        public IEnumerator DeathHappensOnce_ScoresOnce_AndTheBodyRagdolls()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Gunman);
            Stage(enemy, 3f);
            int deaths = 0;
            System.Action<Actor, DamageInfo> count = (a, d) => deaths++;
            enemy.OnDied += count;
            Hit(enemy, 40f, DamageSource.Bullet);
            Assert.AreEqual(0L, Run.TotalScore, "damage alone scored");
            Hit(enemy, 500f, DamageSource.Bullet);
            Hit(enemy, 500f, DamageSource.Bullet);
            Hit(enemy, 500f, DamageSource.Kick);
            enemy.OnDied -= count;
            Assert.AreEqual(1, deaths);
            Assert.AreEqual(500L, Run.TotalScore);
            Assert.AreEqual(1, Run.Kills);
            Assert.AreEqual(CharacterRig.AnimState.Death, enemy.Rig.State);
            Assert.IsFalse(enemy.GetComponent<CharacterController>().enabled);

            Transform skull = Part(enemy, "skull");
            float standing = skull.position.y;
            // Game time: slow motion after the breach stretches real seconds.
            yield return new WaitForSeconds(1.6f);
            Assert.IsTrue(enemy.gameObject.activeSelf, "the body vanished");
            Assert.Less(skull.position.y, standing - 0.8f, "the body did not fall");
            Assert.Greater(skull.position.y, -0.1f, "the body went through the floor");
            yield return new WaitForSeconds(3.2f);
            foreach (Rigidbody body in enemy.Rig.Ragdoll.Bodies)
            {
                Assert.IsTrue(body.isKinematic, body.name + " is still simulating");
            }
        }

        [UnityTest]
        public IEnumerator RepeatedSpawnAndDeathCyclesRestoreThePose()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Runner);
            Vector3 at = Stage(enemy, 3f);
            yield return Seconds(0.3f);
            Rigidbody[] bodies = enemy.Rig.Ragdoll.Bodies;
            var rest = new Vector3[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                rest[i] = bodies[i].transform.localPosition;
            }

            int objects = Object.FindObjectsOfType<Transform>(true).Length;
            for (int cycle = 0; cycle < 8; cycle++)
            {
                Hit(enemy, 500f, DamageSource.Kick);
                yield return Seconds(0.25f);
                enemy.Despawn();
                enemy.Spawn(at, Quaternion.LookRotation(Vector3.back));
                yield return null;
                Assert.IsTrue(enemy.IsAlive);
                Assert.AreEqual(enemy.MaxHealth, enemy.Health);
                Assert.IsFalse(enemy.Rig.Ragdoll.IsActive);
                for (int i = 1; i < bodies.Length; i++)
                {
                    Assert.IsTrue(bodies[i].isKinematic);
                    Assert.Less(Vector3.Distance(rest[i], bodies[i].transform.localPosition), 0.01f,
                        bodies[i].name + " came back bent after cycle " + cycle);
                }
            }

            Assert.AreEqual(objects, Object.FindObjectsOfType<Transform>(true).Length, "objects accumulated");
        }

        [UnityTest]
        public IEnumerator AnimationStatesFollowWhatHappens()
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(EnemyKind.Gunman);
            Stage(enemy, 3f);
            CharacterRig rig = enemy.Rig;
            yield return Seconds(0.4f);
            Assert.AreEqual(CharacterRig.AnimState.Idle, rig.State);

            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                enemy.Walk(Vector3.right * 1.5f, Time.deltaTime);
                yield return null;
            }

            Assert.AreEqual(CharacterRig.AnimState.Walk, rig.State);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                enemy.Walk(Vector3.left * 6f, Time.deltaTime);
                yield return null;
            }

            Assert.AreEqual(CharacterRig.AnimState.Run, rig.State);
            yield return Seconds(0.6f);
            rig.Current = CharacterRig.Pose.Aim;
            yield return null;
            Assert.AreEqual(CharacterRig.AnimState.Aim, rig.State);
            rig.Fire();
            yield return null;
            Assert.AreEqual(CharacterRig.AnimState.Fire, rig.State);
            yield return Seconds(0.3f);
            Hit(enemy, 10f, DamageSource.Bullet);
            // Checked at once: the flash is shorter than one slow frame.
            Assert.IsTrue(rig.IsFlashing, "no hit flash");
            yield return null;
            Assert.AreEqual(CharacterRig.AnimState.Hit, rig.State);
            yield return Seconds(0.4f);
            Assert.IsFalse(rig.IsFlashing, "hit flash stuck on");
            rig.Stagger(0.3f);
            yield return null;
            Assert.AreEqual(CharacterRig.AnimState.Stagger, rig.State);
            yield return Seconds(0.5f);
            Hit(enemy, 30f, DamageSource.Kick);
            yield return null;
            yield return null;
            Assert.That(rig.State, Is.EqualTo(CharacterRig.AnimState.Knockback).Or.EqualTo(CharacterRig.AnimState.Fall));
            Hit(enemy, 500f, DamageSource.Bullet);
            Assert.AreEqual(CharacterRig.AnimState.Death, rig.State);
        }

        [UnityTest]
        public IEnumerator BruiserWindsUpBeforeRushing_BodyShotsDoNotStopIt_AHeadShotDoes()
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            EnemyAI bruiser = Wake(EnemyKind.Bruiser, 7f);
            CharacterRig rig = bruiser.Actor.Rig;
            yield return Until(() => rig.State == CharacterRig.AnimState.Charge, 4f, "never wound up a charge");

            Hit(bruiser.Actor, 40f, DamageSource.Bullet);
            yield return Seconds(0.3f);
            Assert.AreEqual(EnemyAI.State.Aiming, bruiser.Current, "a body shot stopped the charge");

            Hit(bruiser.Actor, 40f, DamageSource.Bullet, true);
            yield return null;
            Assert.AreEqual(EnemyAI.State.Recovering, bruiser.Current, "a head shot did not stop the charge");
            Assert.AreEqual(CharacterRig.AnimState.Stagger, rig.State);
            yield return Seconds(0.8f);
            Assert.AreEqual(100f, Health.Health, "the interrupted charge still landed");
        }

        [UnityTest]
        public IEnumerator BruiserChargeThatIsNotStoppedHitsHard()
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            float started = Time.time;
            EnemyAI bruiser = Wake(EnemyKind.Bruiser, 7f);
            float hurtAt = 0f;
            Health.OnDamaged += (amount, from) => hurtAt = Time.time;
            yield return Until(() => Health.Health < 100f, 7f, "the charge never connected");
            Assert.AreEqual(70f, Health.Health, 0.01f);
            Assert.Greater(hurtAt - started, 1.5f, "hit without time to react");
        }

        [UnityTest]
        public IEnumerator GunmanShowsItsAimBeforeFiring_AndAHitBreaksIt()
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            EnemyAI gunman = Wake(EnemyKind.Gunman, 7f);
            LineRenderer sight = gunman.GetComponentInChildren<LineRenderer>(true);
            yield return Until(() => gunman.Current == EnemyAI.State.Aiming, 8f, "never aimed");
            yield return null;
            Assert.IsTrue(sight.enabled, "no aiming line");
            Assert.AreEqual(100f, Health.Health, "fired without warning");
            Hit(gunman.Actor, 40f, DamageSource.Bullet);
            yield return null;
            Assert.AreEqual(EnemyAI.State.Recovering, gunman.Current);
            Assert.IsFalse(sight.enabled, "aiming line left on");
        }

        [UnityTest]
        public IEnumerator ResetDuringCombatLeavesNothingBehind()
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            EnemyAI bruiser = Wake(EnemyKind.Bruiser, 7f);
            Actor corpse = Enemy(EnemyKind.Gunman);
            Hit(corpse, 500f, DamageSource.Kick);
            yield return Until(() => bruiser.Current == EnemyAI.State.Attacking, 6f, "no charge to interrupt");
            Weapon.ResetWeapon();
            Input.Click();
            yield return Seconds(0.3f);
            Input.Press(KeyCode.T);
            yield return null;
            yield return null;
            Assert.IsTrue(Weapon.IsReloading, "nothing to interrupt on the weapon");
            Game.Breach.RequestHitStop(0.1f);
            yield return BackToTitle();
            Assert.IsFalse(Weapon.IsReloading, "reload survived the reset");
            Assert.AreEqual(Weapon.MagazineSize, Weapon.Ammo);
            Assert.AreEqual(1f, Time.timeScale, "hit-stop survived the reset");
            Assert.AreEqual(0, Object.FindObjectsOfType<Actor>().Length);
            Assert.AreEqual(100f, Health.Health);

            yield return Breach(KeyCode.Q);
            for (int i = 0; i < Rooms.CurrentRoom.ActiveCount; i++)
            {
                Actor actor = Rooms.CurrentRoom.Active(i).Actor;
                Assert.IsFalse(actor.Rig.Ragdoll.IsActive, actor.name + " respawned as a ragdoll");
                Assert.IsFalse(actor.Rig.IsDead);
            }
        }
    }
}
