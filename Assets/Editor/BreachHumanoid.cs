using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Breach.Enemies;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Breach.EditorTools
{
    // The skinned bodies: Quaternius' CC0 base character and animation library (see README), each
    // with an Animator Controller, bone-mounted hit volumes that double as the ragdoll, and props.
    // The three hostiles share the model and clips; a Profile is what makes each of them.
    internal static class Humanoid
    {
        private const string Pack = "Assets/ThirdParty/Quaternius/";
        private const string BodyModel = Pack + "UniversalBaseCharacters/Superhero_Male_FullBody.fbx";
        private const string SkinTexture = Pack + "UniversalBaseCharacters/T_Superhero_Male_Ligh.png";
        private const string SkinNormal = Pack + "UniversalBaseCharacters/T_Superhero_Male_Normal.png";
        private const string EyeTexture = Pack + "UniversalBaseCharacters/T_Eye_Brown.png";
        // The variant with root motion disabled: the AI owns every step the character takes.
        private const string ClipFile = Pack + "UniversalAnimationLibrary/UAL1_Standard.fbx";

        // An attack played from one clip: the wind-up runs up to the cocked frame over the time the
        // AI waits, and the strike carries on from there.
        public struct Attack
        {
            public string Clip;
            public float Cock;
            public float WindupSeconds;
            public float StrikeSpeed;
        }

        public sealed class Profile
        {
            public string Name;
            public bool Armed;
            // Uniform size of the whole figure.
            public float Height = 1f;
            // Size of the chest and arms about the spine; the head keeps its own size.
            public float Chest = 1f;
            // How much thicker than the gunman the hit volumes are.
            public float Bulk = 1f;
            public Tailor.Style Style;
            public Color Brows;
            public Attack Melee;
            // Locomotion blend: clips, the ground speed at which each is used, and its playback rate.
            public string[] Gaits = { "Idle_Loop", "Walk_Loop", "Walk_Loop", "Jog_Fwd_Loop", "Jog_Fwd_Loop", "Sprint_Loop" };
            public float[] Speeds = { 0f, 0.95f, 1.8f, 3.1f, 4.8f, 7.7f };
            public float[] Rates = { 1f, 1f, 1.9f, 0.65f, 1f, 1f };
        }

        // What a character's props are fitted against: the head's crown and centre, and its bones.
        public sealed class Fitting
        {
            public Animator Animator;
            public Vector3 HeadCentre;
            public float Crown;
            // The dressed body before the chest was scaled, and how to scale it the same way.
            public Vector3[] Dressed;
            public Vector3 Pivot;
            public float Scale;

            // How far forward the chest reaches at this point across and up it.
            public float Front(float x, float y)
            {
                float front = Pivot.z;
                foreach (Vector3 vertex in Dressed)
                {
                    Vector3 at = Pivot + (vertex - Pivot) * Scale;
                    if (Mathf.Abs(at.x - x) < 0.03f && Mathf.Abs(at.y - y) < 0.03f)
                    {
                        front = Mathf.Max(front, at.z);
                    }
                }

                return front;
            }

            public Transform Mounted(HumanBodyBones bone, string name, Vector3 position, Quaternion rotation)
            {
                return Mount(Bone(Animator, bone), name, position, rotation);
            }

            public Vector3 Position(HumanBodyBones bone)
            {
                return At(Animator, bone);
            }
        }

        public sealed class Built
        {
            public Animator Animator;
            public Transform Muzzle;
            public readonly List<Rigidbody> Bodies = new List<Rigidbody>();
            public readonly List<Collider> Volumes = new List<Collider>();
        }

        private static readonly HashSet<string> Imported = new HashSet<string>();

        public static Built Build(Transform body, Profile profile, Action<Fitting> props)
        {
            foreach (string needed in new[] { BodyModel, SkinTexture, SkinNormal, EyeTexture, ClipFile })
            {
                if (!File.Exists(needed))
                {
                    throw new InvalidOperationException("Missing " + needed + " (see README, Characters and animation)");
                }
            }

            ImportModel(BodyModel, false);
            ImportModel(ClipFile, true);
            AnimatorController controller = BuildController(profile);

            var model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BodyModel), body, false);
            model.name = "Model";
            var animator = model.GetComponent<Animator>();
            if (animator == null)
            {
                animator = model.AddComponent<Animator>();
            }

            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(BodyModel).OfType<Avatar>().FirstOrDefault();
            if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
            {
                throw new InvalidOperationException("No valid humanoid avatar in " + BodyModel);
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            // Hit volumes ride on the bones, so they must be posed even when nothing is drawn.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            SkinnedMeshRenderer eyes = skins.First(s => s.name == "Eyes");
            SkinnedMeshRenderer brows = skins.First(s => s.name == "Eyebrows");
            SkinnedMeshRenderer skin = skins.First(s => s != eyes && s != brows);

            if (eyes.bounds.center.z < Bone(animator, HumanBodyBones.Head).position.z)
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            float floor = ToRoot(skin).Apply(skin.sharedMesh.vertices).Min(v => v.y);
            model.transform.localPosition = new Vector3(0f, -floor, 0f);

            Tailor.Marks marks = Measure(animator, skin, eyes, profile.Name);
            Matrix4x4 toRoot = ToRoot(skin);
            float crown = ToRoot(skin).Apply(skin.sharedMesh.vertices).Max(v => v.y);
            Material suit = Tailor.Paint(skin, toRoot, marks, SkinTexture, SkinNormal, profile.Style);
            skin.sharedMesh = Tailor.Cut(skin, toRoot, marks, profile.Style);
            skin.sharedMaterial = suit;
            eyes.sharedMaterial = Art.Mat("Eyes", "FFFFFF", 0f, 0.6f, 0f,
                AssetDatabase.LoadAssetAtPath<Texture2D>(EyeTexture));
            brows.sharedMaterial = Art.Mat(profile.Name + "Brows", ColorUtility.ToHtmlStringRGB(profile.Brows), 0f, 0.35f);
            foreach (SkinnedMeshRenderer renderer in skins)
            {
                renderer.updateWhenOffscreen = true;
            }

            // The broad or slight upper body is a scaled chest bone with the head scaled back, applied
            // after tailoring, which works on the unscaled standing mesh.
            float headAbove = crown - marks.HeadCentre.y;
            Vector3[] dressed = ToRoot(skin).Apply(skin.sharedMesh.vertices).ToArray();
            Vector3 pivot = At(animator, HumanBodyBones.Chest);
            Vector3 headOffset = marks.HeadCentre - At(animator, HumanBodyBones.Head);
            Bone(animator, HumanBodyBones.Chest).localScale *= profile.Chest;
            Bone(animator, HumanBodyBones.Head).localScale /= profile.Chest;
            marks.Neck = At(animator, HumanBodyBones.Neck);
            marks.Chest = At(animator, HumanBodyBones.Chest);
            marks.HeadCentre = At(animator, HumanBodyBones.Head) + headOffset;

            var built = new Built { Animator = animator };
            if (profile.Armed)
            {
                built.Muzzle = Pistol(animator);
            }

            if (props != null)
            {
                props(new Fitting
                {
                    Animator = animator,
                    HeadCentre = marks.HeadCentre,
                    Crown = marks.HeadCentre.y + headAbove,
                    Dressed = dressed,
                    Pivot = pivot,
                    Scale = profile.Chest
                });
            }

            Volumes(animator, marks, built, profile.Bulk);
            // Last, so that props and hit volumes grow with the figure.
            model.transform.localScale *= profile.Height;
            model.transform.localPosition = new Vector3(0f, -floor * profile.Height, 0f);
            return built;
        }

        // ---- import ---------------------------------------------------------------

        private static void ImportModel(string path, bool clips)
        {
            // Once per build is enough for all the characters.
            if (!Imported.Add(path))
            {
                return;
            }

            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.bakeAxisConversion = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = clips;
            importer.isReadable = !clips;
            importer.SaveAndReimport();
            if (!clips)
            {
                return;
            }

            ModelImporterClipAnimation[] list = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in list)
            {
                clip.loopTime = clip.name.EndsWith("_Loop", StringComparison.Ordinal);
                // Everything is baked into the pose: clips never steer the character.
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = list;
            importer.SaveAndReimport();
        }

        // ---- Animator Controller --------------------------------------------------

        private static AnimationClip Clip(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(ClipFile).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == "Armature|" + name);
            if (clip == null)
            {
                throw new InvalidOperationException("No clip Armature|" + name + " in " + ClipFile);
            }

            return clip;
        }

        private static AnimatorController BuildController(Profile profile)
        {
            Directory.CreateDirectory(Art.Root + "/Animation");
            AssetDatabase.Refresh();
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(
                Art.Root + "/Animation/" + profile.Name + ".controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Gait",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].name = "Base";
            controller.layers = layers;

            // Thresholds are each clip's own ground speed (read from the root motion file), with
            // faster copies of walk and jog in between, so feet do not skate at gunman speeds.
            // A bigger figure covers more ground per stride.
            AnimatorState locomotion = Tree(controller, "Locomotion", profile.Gaits,
                profile.Speeds.Select(s => s * profile.Height).ToArray(), profile.Rates);
            Tree(controller, "Crouch", new[] { "Crouch_Idle_Loop", "Crouch_Fwd_Loop" },
                new[] { 0f, 0.73f * profile.Height }, new[] { 1f, 1f });
            AnimatorStateMachine whole = controller.layers[0].stateMachine;
            whole.defaultState = locomotion;
            // There is no fall clip: knockdowns tilt the whole body over this airborne pose.
            State(whole, "Fall", "Jump_Loop", 1f);
            State(whole, "Death", "Death01", 1f);
            if (!profile.Armed)
            {
                Attack attack = profile.Melee;
                State(whole, "Windup", attack.Clip, attack.Cock / attack.WindupSeconds);
                State(whole, "Strike", attack.Clip, attack.StrikeSpeed);
                // Coiled and low: the tell before a charge.
                State(whole, "Charge", "Crouch_Idle_Loop", 1f);
            }

            var mask = new AvatarMask { name = "UpperBody" };
            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                    part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                    part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers);
            }

            AssetDatabase.CreateAsset(mask, Art.Root + "/Animation/" + profile.Name + "UpperBody.mask");

            // Only a character with a gun ever raises this layer, but all share one layer order.
            AnimatorStateMachine arms = Layer(controller, "Arms", mask, profile.Armed ? 1f : 0f);
            arms.defaultState = State(arms, "Ready", "Pistol_Idle_Loop", 1f);
            State(arms, "Aim", "Pistol_Aim_Neutral", 1f);
            State(arms, "Fire", "Pistol_Shoot", 1f);
            // The AI's reload lasts 1.3 s, the first 0.15 s of it showing the last shot's kick.
            State(arms, "Reload", "Pistol_Reload", Clip("Pistol_Reload").length / 1.15f);

            AnimatorStateMachine react = Layer(controller, "React", mask, 0f);
            react.defaultState = react.AddState("None");
            State(react, "Hit", "Hit_Chest", 1f);
            // There is no stagger clip: the head-hit clip slowed down, plus a procedural lean.
            State(react, "Stagger", "Hit_Head", 0.55f);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState Tree(AnimatorController controller, string name, string[] clips,
            float[] thresholds, float[] speeds)
        {
            BlendTree tree;
            AnimatorState state = controller.CreateBlendTreeInController(name, out tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            for (int i = 0; i < clips.Length; i++)
            {
                tree.AddChild(Clip(clips[i]), thresholds[i]);
            }

            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++)
            {
                children[i].timeScale = speeds[i];
            }

            tree.children = children;
            state.speedParameterActive = true;
            state.speedParameter = "Gait";
            return state;
        }

        private static AnimatorState State(AnimatorStateMachine machine, string name, string clip, float speed)
        {
            AnimatorState state = machine.AddState(name);
            state.motion = Clip(clip);
            state.speed = speed;
            return state;
        }

        private static AnimatorStateMachine Layer(AnimatorController controller, string name, AvatarMask mask, float weight)
        {
            var machine = new AnimatorStateMachine { name = name, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(machine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = name,
                defaultWeight = weight,
                avatarMask = mask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = machine
            });
            return machine;
        }

        // ---- measurements ---------------------------------------------------------

        private struct MeshSpace
        {
            public Matrix4x4 Matrix;

            public IEnumerable<Vector3> Apply(Vector3[] vertices)
            {
                Matrix4x4 matrix = Matrix;
                return vertices.Select(v => matrix.MultiplyPoint3x4(v));
            }

            public static implicit operator Matrix4x4(MeshSpace space)
            {
                return space.Matrix;
            }
        }

        // Where a vertex of the standing body sits in the character's own space.
        private static MeshSpace ToRoot(SkinnedMeshRenderer skin)
        {
            Transform root = skin.transform.root;
            return new MeshSpace
            {
                Matrix = root.worldToLocalMatrix * skin.bones[0].localToWorldMatrix * skin.sharedMesh.bindposes[0]
            };
        }

        private static Transform Bone(Animator animator, HumanBodyBones bone)
        {
            Transform found = animator.GetBoneTransform(bone);
            if (found == null)
            {
                throw new InvalidOperationException("Avatar does not map " + bone);
            }

            return found;
        }

        private static Vector3 At(Animator animator, HumanBodyBones bone)
        {
            return animator.transform.root.InverseTransformPoint(Bone(animator, bone).position);
        }

        private static Tailor.Marks Measure(Animator animator, SkinnedMeshRenderer skin, SkinnedMeshRenderer eyes,
            string name)
        {
            Vector3 neck = At(animator, HumanBodyBones.Neck);
            var head = new Bounds(At(animator, HumanBodyBones.Head), Vector3.zero);
            bool any = false;
            foreach (Vector3 v in ToRoot(skin).Apply(skin.sharedMesh.vertices))
            {
                if (v.y > At(animator, HumanBodyBones.Head).y + 0.02f)
                {
                    if (!any)
                    {
                        head = new Bounds(v, Vector3.zero);
                        any = true;
                    }

                    head.Encapsulate(v);
                }
            }

            var marks = new Tailor.Marks
            {
                Neck = neck,
                Pelvis = At(animator, HumanBodyBones.Hips),
                Chest = At(animator, HumanBodyBones.Chest),
                HeadCentre = head.center,
                ElbowLeft = At(animator, HumanBodyBones.LeftLowerArm),
                ElbowRight = At(animator, HumanBodyBones.RightLowerArm),
                WristLeft = At(animator, HumanBodyBones.LeftHand),
                WristRight = At(animator, HumanBodyBones.RightHand),
                EyeY = ToRoot(eyes).Apply(eyes.sharedMesh.vertices).Average(v => v.y),
                AnkleY = At(animator, HumanBodyBones.LeftFoot).y
            };
            // Arms are told apart by which side they are on.
            if (marks.WristLeft.x > 0f)
            {
                Vector3 elbow = marks.ElbowLeft, wrist = marks.WristLeft;
                marks.ElbowLeft = marks.ElbowRight;
                marks.WristLeft = marks.WristRight;
                marks.ElbowRight = elbow;
                marks.WristRight = wrist;
            }

            Debug.Log("BREACH " + name + " landmarks: eyes " + marks.EyeY.ToString("F3") + " neck " + neck.ToString("F3") +
                      " pelvis " + marks.Pelvis.ToString("F3") + " head " + head.center.ToString("F3") + " top " +
                      head.max.y.ToString("F3") + " wrist " + marks.WristRight.ToString("F3") + " scale " +
                      animator.humanScale.ToString("F3"));
            return marks;
        }

        // ---- props ----------------------------------------------------------------

        // A child of a bone placed and turned in the character's space, in metres.
        private static Transform Mount(Transform bone, string name, Vector3 position, Quaternion rotation)
        {
            var node = new GameObject(name).transform;
            node.SetParent(bone, false);
            node.position = bone.root.TransformPoint(position);
            node.rotation = bone.root.rotation * rotation;
            Vector3 scale = bone.lossyScale;
            node.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            return node;
        }

        // The pistol is fitted while the body holds the aiming pose, so the barrel points where
        // the character faces at the moment it matters.
        private static Transform Pistol(Animator animator)
        {
            Transform[] all = animator.GetComponentsInChildren<Transform>();
            Vector3[] positions = all.Select(t => t.localPosition).ToArray();
            Quaternion[] rotations = all.Select(t => t.localRotation).ToArray();
            Transform hand = Bone(animator, HumanBodyBones.RightHand);
            Vector3 bindHand = hand.position;

            animator.Rebind();
            animator.Play("Locomotion", 0, 0f);
            animator.Play("Aim", 1, 0.9f);
            animator.SetLayerWeight(1, 1f);
            animator.Update(0.1f);
            Vector3 shoulder = At(animator, HumanBodyBones.RightUpperArm);
            Vector3 reach = At(animator, HumanBodyBones.RightHand) - shoulder;
            Debug.Log("BREACH gunman aim pose: hand from shoulder " + reach.ToString("F3"));
            if (Vector3.Distance(bindHand, hand.position) < 0.05f || reach.z < 0.25f)
            {
                throw new InvalidOperationException("The aim pose did not extend the gun hand forwards: " + reach);
            }

            Vector3 grip = Vector3.Lerp(At(animator, HumanBodyBones.RightHand),
                At(animator, HumanBodyBones.RightMiddleProximal), 0.8f);
            Transform gun = Mount(hand, "Pistol", grip, Quaternion.identity);
            Material metal = Art.Mat("GunmanMetal", "23262B", 0.8f, 0.55f);
            Art.Part(gun, "grip", Art.Box(0.034f, 0.11f, 0.05f, 0.008f), Kit.DarkWood,
                new Vector3(0f, -0.018f, -0.012f), new Vector3(14f, 0f, 0f));
            Art.Part(gun, "slide", Art.Box(0.032f, 0.042f, 0.19f, 0.004f), metal, new Vector3(0f, 0.052f, 0.04f));
            Transform muzzle = Art.Node(gun, "Muzzle", new Vector3(0f, 0.052f, 0.14f));

            for (int i = 0; i < all.Length; i++)
            {
                all[i].localPosition = positions[i];
                all[i].localRotation = rotations[i];
            }

            return muzzle;
        }

        // ---- hit volumes and ragdoll ----------------------------------------------

        private static void Volumes(Animator animator, Tailor.Marks marks, Built built, float bulk)
        {
            Transform hipsBone = Bone(animator, HumanBodyBones.Hips);
            Transform hips = Mount(hipsBone, "hips", marks.Pelvis, Quaternion.identity);
            var box = hips.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.36f * bulk, 0.24f, 0.28f * bulk);
            Rigidbody pelvis = Part(built, hipsBone, null, 12f, box, false);

            float low = marks.Pelvis.y + 0.1f;
            float high = marks.Neck.y + 0.02f;
            Transform chestBone = Bone(animator, HumanBodyBones.Chest);
            Transform chest = Mount(chestBone, "chest",
                new Vector3(0f, (low + high) * 0.5f, marks.Chest.z), Quaternion.identity);
            box = chest.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(0.44f * bulk, high - low, 0.3f * bulk);
            Rigidbody trunk = Part(built, chestBone, pelvis, 18f, box, false);
            Limits(trunk, Vector3.right, -25f, 45f, 20f, 20f);

            Transform headBone = Bone(animator, HumanBodyBones.Head);
            Transform skull = Mount(headBone, "skull", marks.HeadCentre + Vector3.down * 0.02f, Quaternion.identity);
            var sphere = skull.gameObject.AddComponent<SphereCollider>();
            sphere.radius = 0.15f;
            Limits(Part(built, headBone, trunk, 4f, sphere, true), Vector3.right, -45f, 45f, 30f, 30f);

            foreach (bool left in new[] { true, false })
            {
                Rigidbody upper = Limbed(animator, built,
                    left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                    left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                    trunk, 3f, 0.07f * bulk, 0f, "arm");
                // Twisting about the forward axis is what raises and lowers an outstretched arm.
                Limits(upper, Vector3.forward, -80f, 80f, 70f, 60f);
                Limits(Limbed(animator, built,
                    left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                    left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                    upper, 2f, 0.055f * bulk, 0.09f, "forearm"), Vector3.up, -110f, 110f, 10f, 10f);
                Rigidbody thigh = Limbed(animator, built,
                    left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg,
                    left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg,
                    pelvis, 8f, 0.095f * bulk, 0f, "upperleg");
                Limits(thigh, Vector3.right, -100f, 45f, 30f, 20f);
                Limits(Limbed(animator, built,
                    left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg,
                    left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot,
                    thigh, 5f, 0.075f * bulk, 0f, "lowerleg"), Vector3.right, -10f, 130f, 8f, 8f);
            }
        }

        private static Rigidbody Limbed(Animator animator, Built built, HumanBodyBones from, HumanBodyBones to,
            Rigidbody parent, float mass, float radius, float beyond, string name)
        {
            Vector3 start = At(animator, from);
            Vector3 along = At(animator, to) - start;
            float length = along.magnitude + beyond;
            Transform bone = Bone(animator, from);
            Transform node = Mount(bone, name, start, Quaternion.FromToRotation(Vector3.down, along.normalized));
            var capsule = node.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, -length * 0.5f, 0f);
            capsule.radius = radius;
            capsule.height = length + radius;
            return Part(built, bone, parent, mass, capsule, false);
        }

        // Kinematic trigger while alive; the joint takes over when the body is let go.
        private static Rigidbody Part(Built built, Transform bone, Rigidbody parent, float mass, Collider volume, bool head)
        {
            volume.isTrigger = true;
            var hitbox = volume.gameObject.AddComponent<Hitbox>();
            if (head)
            {
                Art.Set(hitbox, "head", true);
            }

            var body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.drag = 0.15f;
            body.angularDrag = 1.5f;
            body.isKinematic = true;
            if (parent != null)
            {
                var joint = bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.enableProjection = true;
                joint.enablePreprocessing = false;
            }

            built.Bodies.Add(body);
            built.Volumes.Add(volume);
            return body;
        }

        // Limits are given about the character's axes, whatever way the bone's own axes point.
        private static void Limits(Rigidbody part, Vector3 axis, float low, float high, float swing, float twist)
        {
            var joint = part.GetComponent<CharacterJoint>();
            joint.axis = part.transform.InverseTransformDirection(axis);
            joint.swingAxis = part.transform.InverseTransformDirection(axis == Vector3.forward ? Vector3.up : Vector3.forward);
            joint.lowTwistLimit = new SoftJointLimit { limit = low };
            joint.highTwistLimit = new SoftJointLimit { limit = high };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = twist };
        }
    }
}
