using System.Collections;
using System.Collections.Generic;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Breach.PlayTests
{
    // The three hostiles' skinned bodies, Animators and bone-mounted hit volumes. The queries go through
    // Unity's Animator, so what is asserted is what is actually playing.
    public sealed class HumanoidTests : BreachTestBase
    {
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

        private static Animator Body(Actor actor)
        {
            Animator animator = actor.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator, actor.name + " has no Animator");
            return animator;
        }

        private static Transform Named(Actor actor, string name)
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

        private static void Playing(Animator animator, string layer, string state, string when)
        {
            int index = animator.GetLayerIndex(layer);
            Assert.GreaterOrEqual(index, 0, "no layer " + layer);
            AnimatorStateInfo info = animator.IsInTransition(index)
                ? animator.GetNextAnimatorStateInfo(index)
                : animator.GetCurrentAnimatorStateInfo(index);
            Assert.IsTrue(info.IsName(state), when + ": " + layer + " is not playing " + state);
        }

        private static float LayerWeight(Animator animator, string layer)
        {
            return animator.GetLayerWeight(animator.GetLayerIndex(layer));
        }

        private static void Hurt(Actor actor, float amount, DamageSource source)
        {
            actor.ApplyDamage(new DamageInfo(amount, actor.transform.position + Vector3.up * 1.2f,
                Vector3.forward * (source == DamageSource.Bullet ? 3.5f : 10f), source, false));
        }

        private static IEnumerator Move(Actor actor, Vector3 velocity, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                actor.Walk(velocity, Time.deltaTime);
                yield return null;
            }
        }

        // Steps the game on a fixed clock: after a real-time wait, one slow frame can skip a whole
        // reaction, or end the wait before the Animator has seen what was just asked of it.
        private static IEnumerator Frames(int count)
        {
            Time.captureFramerate = 60;
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }

            Time.captureFramerate = 0;
        }

        private static void AssertVolumeLayers(Actor actor, int layer, string when)
        {
            Hitbox[] volumes = actor.GetComponentsInChildren<Hitbox>(true);
            Assert.GreaterOrEqual(volumes.Length, 11, "too few hit volumes");
            foreach (Hitbox volume in volumes)
            {
                Assert.AreEqual(layer, volume.gameObject.layer, volume.name + " " + when);
            }
        }

        [UnityTest]
        public IEnumerator EveryHostileIsASkinnedHumanoid(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(kind);
            Animator animator = Body(enemy);
            Assert.IsNotNull(animator.avatar, "no avatar");
            Assert.IsTrue(animator.avatar.isValid && animator.avatar.isHuman, "avatar is not a valid humanoid");
            Assert.IsNotNull(animator.runtimeAnimatorController, "no Animator Controller");
            Assert.IsFalse(animator.applyRootMotion, "root motion must be off");
            Assert.IsNotNull(enemy.GetComponentInChildren<SkinnedMeshRenderer>(), "no skinned body");
            foreach (MeshFilter filter in enemy.GetComponentsInChildren<MeshFilter>(true))
            {
                CollectionAssert.DoesNotContain(new[] { "hips", "waist", "jaw", "nose", "thigh", "shin", "palm", "shoe" },
                    filter.name, "a primitive body part is still there");
            }

            AssertVolumeLayers(enemy, GameLayers.Hitbox, "is not shootable");
            Assert.AreEqual(kind == EnemyKind.Gunman, enemy.Rig.Muzzle != null, "only the gunman carries a gun");
        }

        [UnityTest]
        public IEnumerator TheThreeReadAsDifferentPeople()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Actor bruiser = Enemy(EnemyKind.Bruiser);
            Actor runner = Enemy(EnemyKind.Runner);
            yield return new WaitForSeconds(0.4f);

            // Head height above each one's own feet: spawn points are not all at one level.
            System.Func<Actor, float> head = a => a.transform.InverseTransformPoint(Named(a, "skull").position).y;
            string heights = "gunman " + head(gunman).ToString("F3") + " bruiser " + head(bruiser).ToString("F3") +
                             " runner " + head(runner).ToString("F3");
            Debug.Log("HEADS " + heights);
            Assert.Greater(head(bruiser), head(gunman) + 0.1f, "the bruiser is not taller: " + heights);
            Assert.Less(head(runner), head(gunman) - 0.02f, "the runner is not shorter: " + heights);
            float chest = Named(gunman, "chest").GetComponent<BoxCollider>().bounds.size.magnitude;
            Assert.Greater(Named(bruiser, "chest").GetComponent<BoxCollider>().bounds.size.magnitude, chest * 1.2f,
                "the bruiser is not broader");

            var outfits = new HashSet<Material>();
            foreach (Actor enemy in new[] { gunman, bruiser, runner })
            {
                SkinnedMeshRenderer largest = null;
                foreach (SkinnedMeshRenderer skin in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (largest == null || skin.sharedMesh.vertexCount > largest.sharedMesh.vertexCount)
                    {
                        largest = skin;
                    }
                }

                Assert.IsNotNull(largest, enemy.name + " has no skinned body");
                outfits.Add(largest.sharedMaterial);
            }

            Assert.AreEqual(3, outfits.Count, "two characters wear the same clothes");
            Assert.IsNull(Rooms.CurrentRoom.GetComponentInChildren<CivilianAI>().GetComponentInChildren<Animator>(true),
                "civilians were not part of this change");
        }

        [UnityTest]
        public IEnumerator MeleeStatesFollowTheAttack([Values(EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(kind);
            Stage(enemy, 3f);
            Animator animator = Body(enemy);
            CharacterRig rig = enemy.Rig;
            yield return new WaitForSeconds(0.4f);
            Playing(animator, "Base", "Locomotion", "standing");

            rig.Current = CharacterRig.Pose.Windup;
            yield return new WaitForSeconds(kind == EnemyKind.Bruiser ? 0.55f : 0.35f);
            Playing(animator, "Base", "Windup", "winding up");
            Assert.Less(LayerWeight(animator, "Arms"), 0.05f, "a melee fighter raised a gun arm");
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            float cocked = enemy.transform.InverseTransformPoint(hand.position).z;

            rig.Current = CharacterRig.Pose.Strike;
            float reach = float.MinValue;
            for (float t = 0f; t < (kind == EnemyKind.Bruiser ? 0.22f : 0.16f); t += Time.deltaTime)
            {
                yield return null;
                reach = Mathf.Max(reach, enemy.transform.InverseTransformPoint(hand.position).z);
            }

            Playing(animator, "Base", "Strike", "striking");
            Assert.Greater(reach - cocked, 0.25f, "the strike never drives the hand forwards");

            rig.Current = CharacterRig.Pose.Idle;
            yield return new WaitForSeconds(0.7f);
            Playing(animator, "Base", "Locomotion", "after the blow");

            if (kind == EnemyKind.Bruiser)
            {
                rig.Current = CharacterRig.Pose.Charge;
                yield return new WaitForSeconds(0.4f);
                Playing(animator, "Base", "Charge", "about to charge");
            }
        }

        [UnityTest]
        public IEnumerator RushingBodiesLeanIn([Values(EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(kind);
            Stage(enemy, 8f);
            Animator animator = Body(enemy);
            yield return new WaitForSeconds(0.3f);
            Vector3 ahead = enemy.transform.forward;
            // How far the trunk tips forwards, from the hips to the neck.
            System.Func<float> tip = () => Vector3.Dot((animator.GetBoneTransform(HumanBodyBones.Neck).position -
                animator.GetBoneTransform(HumanBodyBones.Hips).position).normalized, ahead);
            float standing = tip();

            if (kind == EnemyKind.Bruiser)
            {
                enemy.Rig.Current = CharacterRig.Pose.Rush;
            }

            float speed = kind == EnemyKind.Bruiser ? 8.5f : 6.2f;
            float lowest = float.MaxValue;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                enemy.Walk(ahead * speed, Time.deltaTime);
                yield return null;
                foreach (HumanBodyBones toe in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
                {
                    float height = animator.GetBoneTransform(toe).position.y - enemy.transform.position.y;
                    lowest = Mathf.Min(lowest, height);
                }
            }

            Assert.Greater(tip(), standing + 0.15f, "no lean into the run");
            Assert.Greater(lowest, -0.04f, "a foot went through the floor");

            enemy.Rig.Current = CharacterRig.Pose.Idle;
            yield return new WaitForSeconds(0.8f);
            Assert.Less(tip(), standing + 0.08f, "still leaning at rest");
        }

        [UnityTest]
        public IEnumerator AMeleeAttackByTheAIPlaysItsClips([Values(EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            Actor enemy = Enemy(kind);
            Stage(enemy, 1.4f);
            Animator animator = Body(enemy);
            yield return new WaitForSeconds(0.2f);
            float health = Health.Health;
            EnemyAI ai = enemy.GetComponent<EnemyAI>();
            ai.Prepare(Player, Health, null);
            ai.Alert(0.05f);

            bool wound = false;
            bool struck = false;
            // A runner circles for a couple of seconds before it cuts in.
            for (float t = 0f; t < 6f && !struck; t += Time.deltaTime)
            {
                yield return null;
                AnimatorStateInfo info = animator.IsInTransition(0)
                    ? animator.GetNextAnimatorStateInfo(0)
                    : animator.GetCurrentAnimatorStateInfo(0);
                wound |= info.IsName("Windup");
                struck |= info.IsName("Strike");
            }

            Assert.IsTrue(wound, "attacked without a wind-up clip");
            Assert.IsTrue(struck, "attacked without a strike clip");
            Assert.Less(Health.Health, health, "the blow never landed");
        }

        [UnityTest]
        public IEnumerator AnimatorStatesFollowTheCharacter()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            CharacterRig rig = gunman.Rig;
            yield return Seconds(0.6f);
            Playing(animator, "Base", "Locomotion", "standing");
            Assert.Less(animator.GetFloat("Speed"), 0.2f, "standing but moving");

            // The gunman faces the player, who is behind -Z, so -Z is forwards.
            yield return Move(gunman, Vector3.back * 1.5f, 0.6f);
            Assert.That(animator.GetFloat("Speed"), Is.InRange(1f, 2f), "walk speed");
            Assert.AreEqual(1f, animator.GetFloat("Gait"), "walking forwards");
            yield return Move(gunman, Vector3.forward * 1.5f, 0.6f);
            Assert.AreEqual(-1f, animator.GetFloat("Gait"), "backing away plays the walk backwards");
            yield return Move(gunman, Vector3.right * 6f, 0.5f);
            Assert.Greater(animator.GetFloat("Speed"), 3.5f, "run speed");
            yield return Seconds(0.8f);

            rig.Current = CharacterRig.Pose.Crouch;
            yield return Seconds(0.4f);
            Playing(animator, "Base", "Crouch", "in cover");
            rig.Current = CharacterRig.Pose.Aim;
            yield return Seconds(0.4f);
            Playing(animator, "Base", "Locomotion", "aiming");
            Playing(animator, "Arms", "Aim", "aiming");
            rig.Fire();
            yield return null;
            yield return null;
            Playing(animator, "Arms", "Fire", "firing");
            yield return Seconds(0.7f);
            Playing(animator, "Arms", "Aim", "after the shot");
            rig.Current = CharacterRig.Pose.Reload;
            yield return Seconds(0.3f);
            Playing(animator, "Arms", "Reload", "reloading");
            rig.Current = CharacterRig.Pose.Idle;
            yield return Seconds(0.3f);
            Playing(animator, "Arms", "Ready", "at ease");

            Hurt(gunman, 10f, DamageSource.Bullet);
            yield return Frames(8);
            Playing(animator, "React", "Hit", "after a hit");
            Assert.Greater(LayerWeight(animator, "React"), 0.5f, "the hit reaction is invisible");
            yield return new WaitForSeconds(0.8f);
            Assert.Less(LayerWeight(animator, "React"), 0.05f, "the hit reaction never ends");
            rig.Stagger(0.5f);
            yield return Seconds(0.15f);
            Playing(animator, "React", "Stagger", "staggered");
        }

        [UnityTest]
        public IEnumerator GaitHoldsWhileABackingBodyComesToRest()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            yield return Seconds(0.3f);
            yield return Move(gunman, Vector3.forward * 1.5f, 0.6f);
            Assert.AreEqual(-1f, animator.GetFloat("Gait"), "backing away");

            yield return null;
            yield return null;
            Assert.Greater(animator.GetFloat("Speed"), 0.25f, "already at rest, nothing to check");
            Assert.AreEqual(-1f, animator.GetFloat("Gait"), "the legs flipped to walking forwards while slowing");
            yield return Seconds(0.8f);
            Assert.AreEqual(1f, animator.GetFloat("Gait"), "at rest");
        }

        [UnityTest]
        public IEnumerator ReactionsRestartAndGiveWayInOrder()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            CharacterRig rig = gunman.Rig;
            yield return Seconds(0.3f);

            rig.Stagger(0.3f);
            // Game time: slow motion would otherwise hide a clip that never restarts.
            yield return new WaitForSeconds(1.5f);
            rig.Stagger(0.3f);
            yield return Frames(9);
            int react = animator.GetLayerIndex("React");
            AnimatorStateInfo info = animator.IsInTransition(react)
                ? animator.GetNextAnimatorStateInfo(react)
                : animator.GetCurrentAnimatorStateInfo(react);
            Assert.IsTrue(info.IsName("Stagger"), "not staggering");
            Assert.Less(info.normalizedTime, 0.6f, "a second stagger showed the frozen end of the first");

            yield return Seconds(1f);
            rig.Stagger(0.08f);
            Hurt(gunman, 10f, DamageSource.Bullet);
            yield return Frames(10);
            Playing(animator, "React", "Hit", "the stagger ended with the hit still landing");

            rig.Current = CharacterRig.Pose.Aim;
            yield return Seconds(0.6f);
            rig.Fire();
            rig.Current = CharacterRig.Pose.Reload;
            yield return Frames(2);
            Playing(animator, "Arms", "Fire", "the last shot lost its kick");
            yield return Frames(14);
            Playing(animator, "Arms", "Reload", "reloading straight after the last shot");
        }

        [UnityTest]
        public IEnumerator TheBodyGivesWithTheDirectionOfAHit()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Transform body = Body(gunman).transform.parent;
            yield return Seconds(0.3f);

            foreach (Vector3 push in new[] { Vector3.forward, Vector3.right, Vector3.left })
            {
                gunman.ApplyDamage(new DamageInfo(5f, gunman.transform.position + Vector3.up * 1.2f,
                    push * 3.5f, DamageSource.Bullet, false));
                yield return Frames(3);
                Assert.Greater(Vector3.Dot(body.up, push), 0.04f, "no give away from a hit towards " + push);
                // Game time: the breach's slow motion stretches the reaction in real time.
                yield return new WaitForSeconds(0.6f);
                Assert.Less(Vector3.Angle(body.up, Vector3.up), 0.5f, "the body stayed tipped");
            }
        }

        [UnityTest]
        public IEnumerator TheGunArmLowersIntoTheDeathClip_WithoutSnapping()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            gunman.Rig.Current = CharacterRig.Pose.Aim;
            yield return Seconds(0.6f);

            // The shot leaves from the raised pistol: ahead of the body, at chest height.
            Vector3 muzzle = gunman.transform.InverseTransformPoint(gunman.Rig.Muzzle.position);
            Assert.Greater(muzzle.z, 0.3f, "muzzle behind the body");
            Assert.That(muzzle.y, Is.InRange(1.15f, 1.75f), "muzzle height");
            // The slump after the clip pushes these two down.
            Assert.AreEqual(animator.GetBoneTransform(HumanBodyBones.Hips), gunman.Rig.Ragdoll.Bodies[0].transform);
            Assert.AreEqual(animator.GetBoneTransform(HumanBodyBones.Chest), gunman.Rig.Ragdoll.Bodies[1].transform);

            Hurt(gunman, 500f, DamageSource.Bullet);
            yield return null;
            Assert.That(LayerWeight(animator, "Arms"), Is.InRange(0.3f, 1f), "the arms snapped down");
            yield return new WaitForSeconds(0.15f);
            Assert.Less(LayerWeight(animator, "Arms"), 0.05f, "the arms never gave way to the death clip");
        }

        [UnityTest]
        public IEnumerator DeathClipPlaysOnce_ThenHandsOverToTheRagdoll(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(kind);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            yield return Seconds(0.3f);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            float standing = head.position.y;
            int deaths = 0;
            System.Action<Actor, DamageInfo> count = (a, d) => deaths++;
            gunman.OnDied += count;
            Hurt(gunman, 500f, DamageSource.Bullet);
            AssertVolumeLayers(gunman, GameLayers.Corpse, "still blocks bullets");
            yield return null;
            yield return null;
            Playing(animator, "Base", "Death", "just shot dead");
            Assert.IsTrue(animator.enabled, "the death clip was skipped");
            long score = Run.TotalScore;
            Assert.Greater(score, 0L, "the kill did not score");
            Hurt(gunman, 500f, DamageSource.Bullet);
            Hurt(gunman, 500f, DamageSource.Kick);
            gunman.OnDied -= count;
            Assert.AreEqual(1, deaths);
            Assert.AreEqual(score, Run.TotalScore, "a corpse scored again");

            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(animator.enabled, "the Animator kept driving a ragdoll");
            Assert.IsTrue(gunman.Rig.Ragdoll.IsActive, "never handed over to the ragdoll");
            yield return Seconds(1.6f);
            Assert.Less(head.position.y, standing - 0.8f, "the body did not fall");
            Assert.Greater(head.position.y, -0.1f, "the body went through the floor");
            yield return new WaitForSeconds(3.2f);
            foreach (Rigidbody body in gunman.Rig.Ragdoll.Bodies)
            {
                Assert.IsTrue(body.isKinematic, body.name + " is still simulating");
            }
        }

        [UnityTest]
        public IEnumerator AKickSendsTheBodyStraightToTheRagdoll(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(kind);
            Stage(gunman, 3f);
            yield return Seconds(0.3f);
            Hurt(gunman, 500f, DamageSource.Kick);
            Assert.IsFalse(Body(gunman).enabled);
            Assert.IsTrue(gunman.Rig.Ragdoll.IsActive);
        }

        [UnityTest]
        public IEnumerator BulletsLandWhileTheGunmanAimsAndFires()
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            Weapon.ResetWeapon();
            gunman.Rig.Current = CharacterRig.Pose.Aim;
            yield return Seconds(0.5f);
            Player.LookAtPoint(Named(gunman, "chest").position);
            yield return null;
            Player.LookAtPoint(Named(gunman, "chest").position);
            Input.Click();
            yield return Frames(6);
            Assert.AreEqual(gunman.MaxHealth - 40f, gunman.Health, "the shot at an aiming gunman missed");
            Playing(animator, "React", "Hit", "shot while aiming");

            yield return Seconds(0.3f);
            gunman.Rig.Fire();
            Player.LookAtPoint(Named(gunman, "chest").position);
            Input.Click();
            yield return Seconds(0.1f);
            Assert.AreEqual(gunman.MaxHealth - 80f, gunman.Health, "the shot at a firing gunman missed");
        }

        [UnityTest]
        public IEnumerator HeadAndChestShotsLandOnMeleeBodies(
            [Values(EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor enemy = Enemy(kind);
            Vector3 at = Stage(enemy, 3f);
            Weapon.ResetWeapon();
            yield return Seconds(0.5f);
            Player.LookAtPoint(Named(enemy, "chest").position);
            yield return null;
            Player.LookAtPoint(Named(enemy, "chest").position);
            Input.Click();
            yield return Seconds(0.1f);
            Assert.AreEqual(enemy.MaxHealth - 40f, enemy.Health, "the chest shot missed");

            enemy.Spawn(at, Quaternion.LookRotation(Vector3.back));
            yield return Seconds(0.5f);
            Player.LookAtPoint(Named(enemy, "skull").position);
            Input.Click();
            yield return Seconds(0.1f);
            float headshot = kind == EnemyKind.Bruiser ? 80f : 120f;
            Assert.AreEqual(enemy.MaxHealth - headshot, enemy.Health, "the head shot missed");
        }

        [UnityTest]
        public IEnumerator HitVolumesFollowTheBones(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(kind);
            Stage(gunman, 3f);
            Animator animator = Body(gunman);
            yield return Seconds(0.4f);
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            Transform skull = Named(gunman, "skull");
            Assert.IsTrue(skull.GetComponent<Hitbox>().IsHead);
            Assert.Less(Vector3.Distance(skull.position, head.position), 0.2f, "head volume is off the head");
            float standing = skull.position.y;
            float tall = gunman.GetComponent<CharacterController>().height;
            Assert.That(standing, Is.InRange(tall * 0.84f, tall), "head height");

            // The pose that moves the head most: the gunman's cover, a melee fighter's swing.
            gunman.Rig.Current = kind == EnemyKind.Gunman ? CharacterRig.Pose.Crouch : CharacterRig.Pose.Windup;
            yield return new WaitForSeconds(0.6f);
            Assert.Less(Vector3.Distance(skull.position, head.position), 0.22f, "head volume did not follow the pose");
            if (kind == EnemyKind.Gunman)
            {
                Assert.Less(skull.position.y, standing - 0.2f, "the crouch did not lower the head");
            }
            AssertVolumeLayers(gunman, GameLayers.Hitbox, "is not shootable");
        }

        [UnityTest]
        public IEnumerator OnlyGameplayMovesTheGunman()
        {
            yield return Breach(KeyCode.Q, false);
            Rooms.CombatEnabled = false;
            Actor gunman = Enemy(EnemyKind.Gunman);
            Stage(gunman, 9f);
            Animator animator = Body(gunman);
            Vector3 modelOffset = animator.transform.localPosition;
            yield return Seconds(0.4f);
            Vector3 at = gunman.transform.position;
            gunman.Rig.Current = CharacterRig.Pose.Aim;
            yield return Seconds(1f);
            Assert.Less(Vector3.Distance(at, gunman.transform.position), 0.02f, "a clip moved the character");

            // Crowded at close range, a gunman backs away while watching the player.
            at = Stage(gunman, 3f);
            yield return Seconds(0.2f);
            EnemyAI ai = gunman.GetComponent<EnemyAI>();
            ai.Prepare(Player, Health, null);
            ai.Alert(0.05f);
            yield return Seconds(0.6f);
            Assert.Greater(Vector3.Distance(at, gunman.transform.position), 0.5f, "the AI could not move it");
            Assert.Greater(animator.GetFloat("Speed"), 0.5f, "moving without a walk animation");
            Assert.AreEqual(-1f, animator.GetFloat("Gait"), "backing away played the walk forwards");
            Assert.Less(Vector3.Distance(modelOffset, animator.transform.localPosition), 0.001f,
                "the model drifted off its character");
        }

        // How fast the planted foot drifts, as a share of the body's speed: 0 is a perfect plant,
        // 1 is gliding. The speeds are each character's own, taken from its AI; negative is backing.
        [UnityTest]
        public IEnumerator PlantedFeetDoNotSkate(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(kind);
            float[] speeds = kind == EnemyKind.Gunman ? new[] { 1.5f, -2.6f, 3.1f }
                : kind == EnemyKind.Bruiser ? new[] { 2.4f, 8.5f }
                : new[] { -4.5f, 5.3f, 6.2f };
            // Nobody else in the lane: a figure run into stops the run.
            foreach (Actor other in Rooms.CurrentRoom.GetComponentsInChildren<Actor>())
            {
                if (other != gunman)
                {
                    other.Despawn();
                }
            }

            var report = new System.Text.StringBuilder();
            float worst = 0f;
            // Measured at normal speed: during the breach's slow motion the figures wander.
            while (Time.timeScale < 0.999f)
            {
                yield return null;
            }

            foreach (float speed in speeds)
            {
                // A sprinting foot is down only briefly: sample it twice as often.
                int rate = Mathf.Abs(speed) > 8f ? 120 : 60;
                Time.captureFramerate = rate;
                Stage(gunman, 5f);
                gunman.Spawn(Rooms.CurrentRoom.transform.position + new Vector3(-5.5f, 0.02f, 0f),
                    Quaternion.LookRotation(Vector3.right * Mathf.Sign(speed)));
                Animator animator = Body(gunman);
                Transform[] toes =
                {
                    animator.GetBoneTransform(HumanBodyBones.LeftToes),
                    animator.GetBoneTransform(HumanBodyBones.RightToes)
                };
                Vector3 velocity = Vector3.right * Mathf.Abs(speed);
                // Each sample: which foot is lower, where it is, and how long the step took.
                var samples = new List<KeyValuePair<int, Vector3>>();
                var steps = new List<float>();
                // Short enough that the fastest run stays inside the room.
                int frames = Mathf.Min(160 * rate / 60, (int)(11f / Mathf.Abs(speed) * rate));
                Vector3 from = gunman.transform.position;
                float walked = 0f;
                for (int frame = 0; frame < frames; frame++)
                {
                    gunman.Walk(velocity, Time.deltaTime);
                    walked += Mathf.Abs(speed) * Time.deltaTime;
                    yield return null;
                    if (frame > Mathf.Min(40 * rate / 60, frames / 4))
                    {
                        int low = toes[0].position.y <= toes[1].position.y ? 0 : 1;
                        samples.Add(new KeyValuePair<int, Vector3>(low, toes[low].position));
                        steps.Add(Time.deltaTime);
                    }
                }

                var playing = new System.Text.StringBuilder();
                foreach (AnimatorClipInfo clip in animator.GetCurrentAnimatorClipInfo(0))
                {
                    playing.Append(' ').Append(clip.clip.name.Replace("Armature|", "")).Append('=').Append(clip.weight.ToString("F2"));
                }

                Debug.Log("GAIT " + kind + " " + speed + ": covered " +
                          (Vector3.Distance(from, gunman.transform.position) / walked).ToString("F2") + " of the command, Speed " +
                          animator.GetFloat("Speed").ToString("F2") + "," + playing);
                Assert.Greater(Vector3.Distance(from, gunman.transform.position), 0.75f * walked,
                    "something in the room stopped the run at " + speed);
                float ground = float.MaxValue;
                foreach (var sample in samples)
                {
                    ground = Mathf.Min(ground, sample.Value.y);
                }

                var drift = new List<float>();
                // The same along the direction of travel: positive slides forwards (clip too slow).
                var along = new List<float>();
                for (int i = 1; i < samples.Count; i++)
                {
                    if (samples[i].Key == samples[i - 1].Key && samples[i].Value.y < ground + 0.045f &&
                        samples[i - 1].Value.y < ground + 0.045f)
                    {
                        Vector3 moved = samples[i].Value - samples[i - 1].Value;
                        moved.y = 0f;
                        drift.Add(moved.magnitude / steps[i]);
                        along.Add(moved.x / steps[i]);
                    }
                }

                Assert.Greater(drift.Count, 5, "no foot ever touched the floor at " + speed);
                drift.Sort();
                along.Sort();
                float share = drift[drift.Count / 2] / Mathf.Abs(speed);
                report.Append(speed).Append(" m/s: ").Append(share.ToString("F2")).Append(" (")
                    .Append(drift.Count).Append(" contacts, along ")
                    .Append((along[along.Count / 2] / Mathf.Abs(speed)).ToString("F2")).Append("); ");
                worst = Mathf.Max(worst, share);
            }

            Time.captureFramerate = 0;
            Debug.Log("FOOT DRIFT " + kind + " " + report);
            Assert.Less(worst, 0.5f, "feet skate: " + report);
        }

        [UnityTest]
        public IEnumerator APooledHumanoidComesBackClean(
            [Values(EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner)] EnemyKind kind)
        {
            yield return Breach(KeyCode.Q);
            Actor gunman = Enemy(kind);
            Vector3 at = Stage(gunman, 3f);
            Animator animator = Body(gunman);
            yield return Seconds(0.3f);

            var bones = new List<Transform>();
            var lengths = new List<float>();
            for (int i = 1; i < (int)HumanBodyBones.LastBone; i++)
            {
                Transform bone = animator.GetBoneTransform((HumanBodyBones)i);
                if (bone != null)
                {
                    bones.Add(bone);
                    lengths.Add(bone.localPosition.magnitude);
                }
            }

            Assert.Greater(bones.Count, 40, "bones not mapped");
            var renderers = gunman.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var materials = new Material[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                materials[i] = renderers[i].sharedMaterial;
            }

            int objects = Object.FindObjectsOfType<Transform>(true).Length;
            for (int cycle = 0; cycle < 6; cycle++)
            {
                Hurt(gunman, 500f, cycle % 2 == 0 ? DamageSource.Kick : DamageSource.Bullet);
                yield return Seconds(0.6f);
                gunman.Despawn();
                gunman.Spawn(at, Quaternion.LookRotation(Vector3.back));
                yield return null;
                yield return null;
                Assert.IsTrue(gunman.IsAlive);
                Assert.AreEqual(gunman.MaxHealth, gunman.Health);
                Assert.IsTrue(animator.enabled, "Animator stayed off");
                Playing(animator, "Base", "Locomotion", "respawned");
                Assert.IsFalse(gunman.Rig.Ragdoll.IsActive);
                AssertVolumeLayers(gunman, GameLayers.Hitbox, "is not shootable after respawn");
                for (int i = 0; i < bones.Count; i++)
                {
                    Assert.AreEqual(lengths[i], bones[i].localPosition.magnitude, 0.01f,
                        bones[i].name + " came back stretched after cycle " + cycle);
                }

                Assert.Greater(animator.GetBoneTransform(HumanBodyBones.Head).position.y, 1.4f,
                    "not standing after cycle " + cycle);
            }

            Hurt(gunman, 10f, DamageSource.Bullet);
            yield return null;
            Assert.IsTrue(gunman.Rig.IsFlashing);
            Assert.AreNotEqual(materials[0], renderers[0].sharedMaterial, "the skinned body did not flash");
            yield return Seconds(0.4f);
            for (int i = 0; i < renderers.Length; i++)
            {
                Assert.AreEqual(materials[i], renderers[i].sharedMaterial, renderers[i].name + " kept the flash");
            }

            Assert.AreEqual(objects, Object.FindObjectsOfType<Transform>(true).Length, "objects accumulated");
        }
    }
}
