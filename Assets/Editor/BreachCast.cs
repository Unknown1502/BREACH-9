using System;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    // Jointed low-poly people and the first-person arms.
    internal static class Cast
    {
        private sealed class Look
        {
            public string Name;
            public Material Jacket, Trousers, Shirt, Skin, Hair, Accent, Shoes;
            public float Build = 1f;
            public float Height = 1f;
            // Damage: head shots multiply the revolver's 40. Zero bullet stun means it shrugs shots off.
            public float Headshot = 3f;
            public float BulletStun = 0.16f;
            public float KnockdownSpeed = 5f;
        }

        // The hostiles are skinned, animated humanoids (see BreachHumanoid); the civilians and the
        // decoy are still the jointed primitives further down.
        public static GameObject Gunman()
        {
            var profile = new Humanoid.Profile
            {
                Armed = true,
                Brows = Art.Hex("17100D"),
                Style = new Tailor.Style
                {
                    Jacket = "7C4F2E", JacketStripe = "A9784C", Lapel = "5E3A20", Shirt = "E8DCBA", Tie = "B81C28",
                    Trousers = "3B251A", TrouserStripe = "5E422F", Shoe = "241512", Sole = "0B0809", Hem = "2C1B10",
                    Button = "2A180E", Hair = "1A120E", Cut = Tailor.HairCut.Slick
                }
            };
            // 3 body shots or 1 head shot.
            return Skinned(new Look { Name = "Gunman" }, EnemyKind.Gunman, 120f, 1f, profile, Fedora);
        }

        public static GameObject Bruiser()
        {
            var look = new Look
            {
                Name = "Bruiser",
                Build = 1.34f,
                Height = 1.13f,
                Headshot = 2f,
                BulletStun = 0f,
                KnockdownSpeed = 8f
            };
            var profile = new Humanoid.Profile
            {
                Chest = 1.14f,
                Bulk = 1.3f,
                Brows = Art.Hex("33190C"),
                Melee = new Humanoid.Attack { Clip = "Sword_Attack", Cock = 0.38f, WindupSeconds = 0.55f, StrikeSpeed = 1.6f },
                // Lumbering: a jog slowed right down. The walk (2.4 m/s) and the charge (8.5 m/s), which
                // are 2.12 and 7.52 before the figure's size, each land on one clip, as blending two
                // slides the feet.
                Speeds = new[] { 0f, 0.95f, 1.06f, 2.12f, 4.8f, 7.52f },
                Rates = new[] { 1f, 1f, 1.12f, 0.44f, 1f, 0.977f },
                Style = new Tailor.Style
                {
                    Jacket = "1D1A1C", Lapel = "2E282A", Shirt = "7A1620", Trousers = "27324A", Shoe = "1A1416",
                    Sole = "0B0809", Hem = "0E0C0D", Button = "4A4244", Hair = "2A1408", SkinTint = "B4927C",
                    Turtleneck = true, Cut = Tailor.HairCut.Chops, Girth = 0.022f, Smoothness = 0.4f
                }
            };
            // 6 body shots or 3 head shots.
            return Skinned(look, EnemyKind.Bruiser, 240f, 0.65f, profile, fitting =>
            {
                // A gold chain hanging on the chest, and knuckles on the right hand.
                Vector3 neck = fitting.Position(HumanBodyBones.Neck);
                for (int i = -4; i <= 4; i++)
                {
                    float x = i * 0.026f;
                    float y = neck.y - 0.07f - (16 - i * i) * 0.008f;
                    Transform link = fitting.Mounted(HumanBodyBones.UpperChest, "chain",
                        new Vector3(x, y, fitting.Front(x, y) + 0.008f), Quaternion.identity);
                    Art.Part(link, "link", Art.Ball(0.016f), Kit.Gold, Vector3.zero);
                }

                Transform knuckles = fitting.Mounted(HumanBodyBones.RightHand, "knuckles",
                    fitting.Position(HumanBodyBones.RightMiddleProximal) + Vector3.up * 0.016f, Quaternion.identity);
                Art.Part(knuckles, "bar", Art.Box(0.028f, 0.022f, 0.098f, 0.008f), Kit.Gold, Vector3.zero);
            });
        }

        public static GameObject Runner()
        {
            var look = new Look { Name = "Runner", Build = 0.88f, Height = 0.97f };
            var profile = new Humanoid.Profile
            {
                Chest = 0.94f,
                Bulk = 0.9f,
                Brows = Art.Hex("4A2410"),
                Melee = new Humanoid.Attack { Clip = "Punch_Cross", Cock = 0.12f, WindupSeconds = 0.35f, StrikeSpeed = 1.8f },
                Style = new Tailor.Style
                {
                    Jacket = "D99A1E", Lapel = "A86F10", CollarPoints = "F2EEE2", Shirt = "B8471C", Trousers = "17706C",
                    Shoe = "3A1F10", Sole = "F2EEE2", Hem = "3A2410", Button = "5A3A10", Hair = "4A2410",
                    Cut = Tailor.HairCut.Full, Girth = -0.006f
                }
            };
            // 2 body shots or 1 head shot.
            return Skinned(look, EnemyKind.Runner, 80f, 1.15f, profile, fitting =>
            {
                // Afro and switchblade.
                Material hair = Art.Mat("HairAuburn", "4A2410", 0f, 0.15f);
                Transform afro = fitting.Mounted(HumanBodyBones.Head, "afro",
                    new Vector3(fitting.HeadCentre.x, fitting.Crown - 0.035f, fitting.HeadCentre.z - 0.04f),
                    Quaternion.identity);
                Art.Part(afro, "puff", Art.Ball(0.14f), hair, Vector3.zero, Vector3.zero, new Vector3(1.1f, 0.95f, 1f));

                Vector3 grip = Vector3.Lerp(fitting.Position(HumanBodyBones.RightHand),
                    fitting.Position(HumanBodyBones.RightMiddleProximal), 0.8f);
                Transform knife = fitting.Mounted(HumanBodyBones.RightHand, "switchblade", grip, Quaternion.identity);
                Art.Part(knife, "handle", Art.Box(0.03f, 0.032f, 0.11f, 0.008f), Kit.Black, new Vector3(0f, -0.012f, 0.01f));
                Art.Part(knife, "blade", Art.Box(0.014f, 0.048f, 0.22f, 0.004f), Art.Mat("Blade", "E8ECF2", 0.9f, 0.85f, 0.25f),
                    new Vector3(0f, -0.012f, 0.17f));
            });
        }

        private static void Fedora(Humanoid.Fitting fitting)
        {
            Transform hat = fitting.Mounted(HumanBodyBones.Head, "Fedora",
                new Vector3(fitting.HeadCentre.x, fitting.Crown - 0.058f, fitting.HeadCentre.z),
                Quaternion.Euler(-5f, 0f, 0f));
            Material felt = Art.Mat("FedoraFelt", "6B442A", 0f, 0.1f);
            Art.Part(hat, "brim", Art.Cylinder(0.158f, 0.014f, 20), felt, Vector3.zero);
            Art.Part(hat, "crown", Art.Cylinder(0.103f, 0.095f, 20), felt, new Vector3(0f, 0.052f, 0f));
            Art.Part(hat, "band", Art.Cylinder(0.106f, 0.024f, 20), Art.Mat("TieRed", "C0202A", 0f, 0.3f),
                new Vector3(0f, 0.022f, 0f));
        }

        private static GameObject Skinned(Look look, EnemyKind kind, float health, float knockback,
            Humanoid.Profile profile, Action<Humanoid.Fitting> props)
        {
            string path = Art.Root + "/Prefabs/" + look.Name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            profile.Name = profile.Style.Name = look.Name;
            profile.Height = look.Height;
            var root = new GameObject(look.Name).transform;
            Controller(root, look);
            Transform body = Art.Node(root, "Body", Vector3.zero);
            Humanoid.Built built = Humanoid.Build(body, profile, props);

            return Finish(root, look, Faction.Hostile, health, knockback, body, built.Muzzle, built.Bodies, built.Volumes,
                rig =>
                {
                    var humanoid = root.gameObject.AddComponent<HumanoidBody>();
                    Art.Set(humanoid, "animator", built.Animator);
                    Art.Set(humanoid, "armed", profile.Armed);
                    if (!profile.Armed)
                    {
                        Art.Set(humanoid, "cockSeconds", profile.Melee.Cock);
                    }

                    Art.Set(rig, "humanoid", humanoid);
                    // The shared salmon flash is nearly skin-coloured, which painted over the clothes
                    // and made a struck humanoid look bare.
                    Art.Set(rig, "flashMaterial", Art.Mat("HitFlashSkinned", "FF2E22", 0f, 0.1f, 0.5f));
                },
                Brain(kind), path);
        }

        public static GameObject Civilian(int variant)
        {
            bool waiter = variant % 2 == 0;
            var look = new Look
            {
                Name = waiter ? "CivilianWaiter" : "CivilianGuest",
                Jacket = waiter ? Art.Mat("DinnerWhite", "F4F1E8", 0f, 0.3f) : Art.Mat("DressBlue", "4FA8E0", 0f, 0.4f),
                Trousers = waiter ? Art.Mat("SlacksBlue", "2B4E8C", 0f, 0.2f) : Art.Mat("DressBlue", "4FA8E0", 0f, 0.4f),
                Shirt = Kit.White,
                Skin = waiter ? Art.Mat("SkinTan", "B97D56", 0f, 0.3f) : Art.Mat("SkinLight", "D29B78", 0f, 0.3f),
                Hair = waiter ? Art.Mat("HairBlack", "17100D", 0f, 0.35f) : Art.Mat("HairBlonde", "D9B45C", 0f, 0.3f),
                Accent = Art.Mat("BowBlue", "1E66C8", 0f, 0.3f),
                Shoes = Kit.Black,
                Build = 0.92f
            };
            return Person(look, Faction.Civilian, 100f, 1f, (torso, head, handRight) =>
            {
                if (waiter)
                {
                    Box(torso, look.Accent, 0f, 0.44f, 0.15f, 0.13f, 0.05f, 0.02f);
                }
                else
                {
                    Art.Part(head, "bouffant", Art.Ball(0.17f), look.Hair, new Vector3(0f, 0.2f, -0.05f), Vector3.zero, new Vector3(1.15f, 1.05f, 1f));
                    Art.Part(torso, "skirt", Art.Lathe("skirt", 14, 0.27f, -0.38f, 0.17f, 0.02f), look.Jacket, new Vector3(0f, 0.02f, 0f));
                }

                return null;
            }, root => root.gameObject.AddComponent<CivilianAI>());
        }

        public static GameObject Decoy()
        {
            var look = new Look { Name = "Decoy", Height = 1f };
            Material hologram = Art.ShaderMat("Hologram", "Breach/Hologram");
            look.Jacket = look.Trousers = look.Shirt = look.Skin = look.Hair = look.Accent = look.Shoes = hologram;
            return Person(look, Faction.Decoy, 1f, 1f, (torso, head, handRight) =>
            {
                Cyl(head, hologram, 0f, 0.25f, 0f, 0.2f, 0.02f);
                Cyl(head, hologram, 0f, 0.32f, 0f, 0.125f, 0.12f);
                return Pistol(handRight);
            }, null);
        }

        private static Action<Transform> Brain(EnemyKind kind)
        {
            return root =>
            {
                var ai = root.gameObject.AddComponent<EnemyAI>();
                Art.Set(ai, "kind", kind);
                if (kind == EnemyKind.Gunman)
                {
                    Art.Set(ai, "sightLine", SightLine(root));
                }
            };
        }

        private static void Controller(Transform root, Look look)
        {
            var controller = root.gameObject.AddComponent<CharacterController>();
            controller.height = 1.82f * look.Height;
            controller.radius = 0.34f * Mathf.Max(1f, look.Build);
            controller.center = new Vector3(0f, controller.height * 0.5f, 0f);
            controller.stepOffset = 0.25f;
            controller.minMoveDistance = 0f;
        }

        private static GameObject Person(Look look, Faction faction, float health, float knockback,
            Func<Transform, Transform, Transform, Transform> extras, Action<Transform> behaviour)
        {
            string path = Art.Root + "/Prefabs/" + look.Name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject(look.Name).transform;
            float w = look.Build;

            Controller(root, look);

            Transform body = Art.Node(root, "Body", Vector3.zero);
            body.localScale = Vector3.one * look.Height;
            Art.Part(body, "hips", Art.Box(0.34f * w, 0.2f, 0.22f * w, 0.07f), look.Trousers, new Vector3(0f, 0.97f, 0f));
            Art.Part(body, "belt", Art.Box(0.35f * w, 0.05f, 0.23f * w, 0.015f), Kit.Black, new Vector3(0f, 1.06f, 0f));

            Transform torso = Art.Node(body, "Torso", new Vector3(0f, 1.05f, 0f));
            Art.Part(torso, "waist", Art.Box(0.34f * w, 0.26f, 0.21f * w, 0.08f), look.Jacket, new Vector3(0f, 0.13f, 0f));
            Art.Part(torso, "chest", Art.Box(0.44f * w, 0.32f, 0.26f * w, 0.1f), look.Jacket, new Vector3(0f, 0.34f, 0f));
            Art.Part(torso, "shirt", Art.Box(0.12f, 0.3f, 0.02f, 0.005f), look.Shirt, new Vector3(0f, 0.34f, 0.13f * w));
            for (int side = -1; side <= 1; side += 2)
            {
                Art.Part(torso, "lapel", Art.Box(0.07f, 0.28f, 0.025f, 0.008f), look.Jacket,
                    new Vector3(side * 0.08f, 0.36f, 0.133f * w), new Vector3(0f, 0f, side * -18f));
            }

            Art.Part(torso, "neck", Art.Cylinder(0.055f, 0.1f, 10), look.Skin, new Vector3(0f, 0.53f, 0f));
            Transform head = Art.Node(torso, "Head", new Vector3(0f, 0.55f, 0f));
            Art.Part(head, "skull", Art.Ball(0.125f), look.Skin, new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.95f, 1.15f, 1f));
            Art.Part(head, "jaw", Art.Box(0.17f, 0.1f, 0.15f, 0.045f), look.Skin, new Vector3(0f, 0.06f, 0.025f));
            Art.Part(head, "nose", Art.Box(0.035f, 0.055f, 0.045f, 0.012f), look.Skin, new Vector3(0f, 0.125f, 0.125f));
            for (int side = -1; side <= 1; side += 2)
            {
                Art.Part(head, "eye", Art.Box(0.032f, 0.018f, 0.01f, 0.004f), Kit.White, new Vector3(side * 0.045f, 0.16f, 0.115f));
                Art.Part(head, "pupil", Art.Box(0.014f, 0.016f, 0.008f, 0.003f), Kit.Black, new Vector3(side * 0.043f, 0.16f, 0.12f));
                Art.Part(head, "brow", Art.Box(0.052f, 0.015f, 0.02f, 0.005f), look.Hair, new Vector3(side * 0.047f, 0.188f, 0.113f), new Vector3(0f, 0f, side * 10f));
                Art.Part(head, "ear", Art.Box(0.025f, 0.055f, 0.035f, 0.01f), look.Skin, new Vector3(side * 0.118f, 0.13f, 0f));
            }

            Art.Part(head, "hair", Art.Ball(0.128f), look.Hair, new Vector3(0f, 0.185f, -0.025f), Vector3.zero, new Vector3(1.02f, 0.85f, 1.02f));

            var arms = new Transform[2];
            var elbows = new Transform[2];
            var legs = new Transform[2];
            var knees = new Transform[2];
            Transform handRight = null;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                arms[i] = Art.Node(torso, "Arm" + i, new Vector3(side * 0.265f * w, 0.45f, 0f));
                Art.Part(arms[i], "shoulder", Art.Ball(0.09f * w), look.Jacket, Vector3.zero);
                Art.Part(arms[i], "upper", Art.Limb(0.075f * w, 0.058f * w, 0.28f), look.Jacket, Vector3.zero);
                elbows[i] = Art.Node(arms[i], "Elbow" + i, new Vector3(0f, -0.29f, 0f));
                Art.Part(elbows[i], "fore", Art.Limb(0.058f * w, 0.042f * w, 0.24f), look.Jacket, Vector3.zero);
                Art.Part(elbows[i], "cuff", Art.Cylinder(0.046f * w, 0.035f, 10), look.Shirt, new Vector3(0f, -0.245f, 0f));
                Transform hand = Art.Node(elbows[i], "Hand" + i, new Vector3(0f, -0.29f, 0f));
                Art.Part(hand, "palm", Art.Box(0.07f, 0.095f, 0.085f, 0.028f), look.Skin, Vector3.zero);
                if (i == 1)
                {
                    handRight = hand;
                }

                legs[i] = Art.Node(body, "Leg" + i, new Vector3(side * 0.105f * w, 0.95f, 0f));
                Art.Part(legs[i], "thigh", Art.Limb(0.095f * w, 0.072f * w, 0.42f), look.Trousers, Vector3.zero);
                knees[i] = Art.Node(legs[i], "Knee" + i, new Vector3(0f, -0.44f, 0f));
                // Flared seventies hems.
                Art.Part(knees[i], "shin", Art.Limb(0.072f * w, 0.085f * w, 0.4f), look.Trousers, Vector3.zero);
                Art.Part(knees[i], "shoe", Art.Box(0.13f, 0.085f, 0.27f, 0.035f), look.Shoes, new Vector3(0f, -0.47f, 0.05f));
            }

            Transform muzzle = extras(torso, head, handRight);

            // Each body part gets its own bullet volume, which becomes the ragdoll on death.
            var bodies = new System.Collections.Generic.List<Rigidbody>();
            var volumes = new System.Collections.Generic.List<Collider>();
            Rigidbody hips = Part(bodies, volumes, body, null, 12f, BoxVolume(body,
                new Vector3(0f, 0.97f, 0f), new Vector3(0.38f * w, 0.26f, 0.28f * w)));
            Rigidbody chest = Part(bodies, volumes, torso, hips, 18f, BoxVolume(torso,
                new Vector3(0f, 0.27f, 0f), new Vector3(0.5f * w, 0.52f, 0.3f * w)));
            Limits(chest, -25f, 45f, 20f, 20f);
            var skull = head.gameObject.AddComponent<SphereCollider>();
            skull.center = new Vector3(0f, 0.15f, 0f);
            skull.radius = 0.17f;
            Limits(Part(bodies, volumes, head, chest, 4f, skull), -45f, 45f, 30f, 30f);
            for (int i = 0; i < 2; i++)
            {
                Rigidbody upper = Part(bodies, volumes, arms[i], chest, 3f, LimbVolume(arms[i], 0.085f * w, 0.36f, -0.14f));
                Limits(upper, -170f, 60f, 80f, 80f);
                Limits(Part(bodies, volumes, elbows[i], upper, 2f, LimbVolume(elbows[i], 0.065f * w, 0.42f, -0.17f)),
                    -140f, 15f, 8f, 8f);
                Rigidbody thigh = Part(bodies, volumes, legs[i], hips, 8f, LimbVolume(legs[i], 0.1f * w, 0.5f, -0.22f));
                Limits(thigh, -100f, 45f, 30f, 20f);
                Limits(Part(bodies, volumes, knees[i], thigh, 5f, LimbVolume(knees[i], 0.085f * w, 0.52f, -0.26f)),
                    -10f, 130f, 8f, 8f);
            }

            return Finish(root, look, faction, health, knockback, body, muzzle, bodies, volumes,
                rig =>
                {
                    Art.Set(rig, "torso", torso);
                    Art.Set(rig, "head", head);
                    Art.Set(rig, "armLeft", arms[0]);
                    Art.Set(rig, "armRight", arms[1]);
                    Art.Set(rig, "elbowLeft", elbows[0]);
                    Art.Set(rig, "elbowRight", elbows[1]);
                    Art.Set(rig, "legLeft", legs[0]);
                    Art.Set(rig, "legRight", legs[1]);
                    Art.Set(rig, "kneeLeft", knees[0]);
                    Art.Set(rig, "kneeRight", knees[1]);
                },
                behaviour, path);
        }

        // The parts every character shares, whatever its body is made of.
        private static GameObject Finish(Transform root, Look look, Faction faction, float health, float knockback,
            Transform body, Transform muzzle, System.Collections.Generic.List<Rigidbody> bodies,
            System.Collections.Generic.List<Collider> volumes, Action<CharacterRig> pose, Action<Transform> behaviour,
            string path)
        {
            var ragdoll = root.gameObject.AddComponent<Ragdoll>();
            Art.Set(ragdoll, "bodies", bodies.ToArray());
            Art.Set(ragdoll, "volumes", volumes.ToArray());

            var rig = root.gameObject.AddComponent<CharacterRig>();
            Art.Set(rig, "ragdoll", ragdoll);
            Art.Set(rig, "flashMaterial", Art.Mat("HitFlash", "FF9A8A", 0f, 0.1f, 0.35f));
            Art.Set(rig, "body", body);
            Art.Set(rig, "muzzle", muzzle);
            pose(rig);

            var actor = root.gameObject.AddComponent<Actor>();
            Art.Set(actor, "faction", faction);
            Art.Set(actor, "maxHealth", health);
            Art.Set(actor, "knockbackScale", knockback);
            Art.Set(actor, "headshotMultiplier", look.Headshot);
            Art.Set(actor, "bulletStun", look.BulletStun);
            Art.Set(actor, "knockdownSpeed", look.KnockdownSpeed);
            Art.Set(actor, "rig", rig);
            if (behaviour != null)
            {
                behaviour(root);
            }

            Kit.SetLayer(root.gameObject, GameLayers.Actor);
            foreach (Collider volume in volumes)
            {
                volume.gameObject.layer = GameLayers.Hitbox;
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
            UnityEngine.Object.DestroyImmediate(root.gameObject);
            return saved;
        }

        private static Collider BoxVolume(Transform node, Vector3 center, Vector3 size)
        {
            var box = node.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        private static Collider LimbVolume(Transform node, float radius, float height, float centerY)
        {
            var capsule = node.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, centerY, 0f);
            capsule.radius = radius;
            capsule.height = height;
            return capsule;
        }

        // Kinematic trigger while alive; the joint takes over when the body is let go.
        private static Rigidbody Part(System.Collections.Generic.List<Rigidbody> bodies,
            System.Collections.Generic.List<Collider> volumes, Transform node, Rigidbody parent, float mass, Collider volume)
        {
            volume.isTrigger = true;
            node.gameObject.AddComponent<Hitbox>();
            if (node.name == "Head")
            {
                Art.Set(node.GetComponent<Hitbox>(), "head", true);
            }

            var rigidbody = node.gameObject.AddComponent<Rigidbody>();
            rigidbody.mass = mass;
            rigidbody.drag = 0.15f;
            rigidbody.angularDrag = 1.5f;
            rigidbody.isKinematic = true;
            if (parent != null)
            {
                var joint = node.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.enableProjection = true;
            }

            bodies.Add(rigidbody);
            volumes.Add(volume);
            return rigidbody;
        }

        // Pitch range and sideways play of a joint, in degrees from the standing pose.
        private static void Limits(Rigidbody part, float low, float high, float swing, float twist)
        {
            var joint = part.GetComponent<CharacterJoint>();
            joint.lowTwistLimit = new SoftJointLimit { limit = low };
            joint.highTwistLimit = new SoftJointLimit { limit = high };
            joint.swing1Limit = new SoftJointLimit { limit = swing };
            joint.swing2Limit = new SoftJointLimit { limit = twist };
        }

        private static LineRenderer SightLine(Transform root)
        {
            var line = new GameObject("SightLine").AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.sharedMaterial = Art.Mat("SightLine", "FF2418", 0f, 0f, 1.6f);
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        private static void Box(Transform parent, Material material, float x, float y, float z, float w, float h, float d)
        {
            Art.Part(parent, "d", Art.Box(w, h, d, Mathf.Min(w, Mathf.Min(h, d)) * 0.3f), material, new Vector3(x, y, z));
        }

        private static void Cyl(Transform parent, Material material, float x, float y, float z, float radius, float height)
        {
            Art.Part(parent, "d", Art.Cylinder(radius, height, 16), material, new Vector3(x, y, z));
        }

        // Held in the hand, barrel along the forearm so it points forward when the arm is raised.
        private static Transform Pistol(Transform hand)
        {
            Art.Part(hand, "grip", Art.Box(0.035f, 0.05f, 0.11f, 0.01f), Kit.DarkWood, new Vector3(0f, -0.04f, 0.035f));
            Art.Part(hand, "slide", Art.Box(0.042f, 0.19f, 0.055f, 0.01f), Kit.Steel, new Vector3(0f, -0.11f, 0.075f));
            return Art.Node(hand, "Muzzle", new Vector3(0f, -0.23f, 0.075f));
        }

        // ---- first person --------------------------------------------------------

        public sealed class Arms
        {
            public Transform GunArm, OffArm, Leg, Muzzle, Drum;
            public Renderer Flash;
        }

        public static Arms BuildViewModel(Transform camera)
        {
            Material sleeve = Art.Mat("BurgundySleeve", "5E1622", 0f, 0.3f);
            Material skin = Art.Mat("SkinTan", "B97D56", 0f, 0.3f);
            Material gunMetal = Art.Mat("GunBlue", "454B55", 0.85f, 0.7f);
            var arms = new Arms();

            // Right arm and revolver. Kept inside the player capsule so it never clips a wall.
            arms.GunArm = Art.Node(camera, "GunArm", new Vector3(0.105f, -0.105f, 0.25f), new Vector3(-1f, -3f, 0f));
            Transform g = arms.GunArm;
            V(g, "barrel", Art.Cylinder(0.011f, 0.13f), gunMetal, new Vector3(0f, 0.022f, 0.09f), new Vector3(90f, 0f, 0f));
            V(g, "rib", Art.Box(0.01f, 0.008f, 0.125f, 0.002f), gunMetal, new Vector3(0f, 0.036f, 0.09f));
            V(g, "sight", Art.Box(0.005f, 0.012f, 0.008f, 0.001f), Kit.Brass, new Vector3(0f, 0.045f, 0.148f));
            arms.Drum = Art.Node(g, "Drum", new Vector3(0f, 0.01f, 0.008f));
            V(arms.Drum, "cylinder", Art.Cylinder(0.024f, 0.048f, 10), Kit.Chrome, Vector3.zero, new Vector3(90f, 0f, 0f));
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                V(arms.Drum, "chamber", Art.Cylinder(0.0055f, 0.004f, 8), Kit.Brass,
                    new Vector3(Mathf.Cos(angle) * 0.014f, Mathf.Sin(angle) * 0.014f, -0.025f), new Vector3(90f, 0f, 0f));
            }

            V(g, "frame", Art.Box(0.02f, 0.03f, 0.075f, 0.005f), gunMetal, new Vector3(0f, 0.012f, -0.005f));
            V(g, "hammer", Art.Box(0.007f, 0.02f, 0.016f, 0.002f), gunMetal, new Vector3(0f, 0.035f, -0.04f), new Vector3(-30f, 0f, 0f));
            V(g, "guard", Art.Box(0.008f, 0.006f, 0.04f, 0.002f), Kit.Brass, new Vector3(0f, -0.02f, 0.008f));
            V(g, "grip", Art.Box(0.024f, 0.07f, 0.034f, 0.009f), Kit.Wood, new Vector3(0f, -0.033f, -0.036f), new Vector3(20f, 0f, 0f));
            V(g, "palm", Art.Box(0.045f, 0.055f, 0.048f, 0.018f), skin, new Vector3(0.006f, -0.038f, -0.036f), new Vector3(20f, 0f, 0f));
            for (int i = 0; i < 3; i++)
            {
                V(g, "finger", Art.Box(0.048f, 0.015f, 0.022f, 0.006f), skin, new Vector3(0.002f, -0.022f - i * 0.017f, -0.012f - i * 0.006f));
            }

            V(g, "thumb", Art.Box(0.015f, 0.016f, 0.052f, 0.006f), skin, new Vector3(-0.022f, -0.006f, -0.024f));
            V(g, "cuff", Art.Cylinder(0.032f, 0.025f), Kit.White, new Vector3(0.016f, -0.058f, -0.082f), new Vector3(62f, -14f, 0f));
            V(g, "forearm", Art.Limb(0.033f, 0.048f, 0.2f), sleeve, new Vector3(0.016f, -0.062f, -0.09f), new Vector3(62f, -14f, 0f));

            arms.Muzzle = Art.Node(g, "Muzzle", new Vector3(0f, 0.022f, 0.162f));
            Material flash = Art.Mat("MuzzleFlash", "FFC24A", 0f, 0f, 4f);
            Transform star = Art.Node(arms.Muzzle, "Flash", new Vector3(0f, 0f, 0.015f));
            // Small enough that the target stays visible behind it.
            star.localScale = Vector3.one * 0.6f;
            var flashMesh = star.gameObject.AddComponent<MeshFilter>();
            flashMesh.sharedMesh = Art.Ball(0.02f);
            arms.Flash = star.gameObject.AddComponent<MeshRenderer>();
            arms.Flash.sharedMaterial = flash;
            for (int i = 0; i < 4; i++)
            {
                V(star, "spike", Art.Box(0.09f, 0.007f, 0.007f, 0.002f), flash, Vector3.zero, new Vector3(0f, 0f, i * 45f));
            }

            // Left hand, shown while reloading, carrying or throwing.
            arms.OffArm = Art.Node(camera, "OffArm", new Vector3(-0.115f, -0.12f, 0.26f));
            V(arms.OffArm, "palm", Art.Box(0.05f, 0.026f, 0.06f, 0.012f), skin, Vector3.zero, new Vector3(-12f, 12f, 8f));
            for (int i = 0; i < 4; i++)
            {
                V(arms.OffArm, "finger", Art.Box(0.011f, 0.016f, 0.042f, 0.004f), skin, new Vector3(-0.018f + i * 0.0125f, 0.006f, 0.045f), new Vector3(-28f, 12f, 0f));
            }

            V(arms.OffArm, "cuff", Art.Cylinder(0.031f, 0.025f), Kit.White, new Vector3(-0.012f, -0.012f, -0.045f), new Vector3(68f, 18f, 0f));
            V(arms.OffArm, "forearm", Art.Limb(0.032f, 0.048f, 0.2f), sleeve, new Vector3(-0.015f, -0.015f, -0.05f), new Vector3(68f, 18f, 0f));

            // Kicking leg, hinged under the camera.
            arms.Leg = Art.Node(camera, "KickLeg", new Vector3(0.07f, -0.34f, 0.04f));
            V(arms.Leg, "shin", Art.Limb(0.062f, 0.055f, 0.3f), Art.Mat("SlacksDark", "2A2430", 0f, 0.2f), Vector3.zero, new Vector3(-90f, 0f, 0f));
            V(arms.Leg, "boot", Art.Box(0.11f, 0.17f, 0.09f, 0.035f), Kit.Leather, new Vector3(0f, 0.03f, 0.35f));
            V(arms.Leg, "sole", Art.Box(0.115f, 0.18f, 0.02f, 0.008f), Kit.Black, new Vector3(0f, 0.03f, 0.4f));

            Kit.SetLayer(arms.GunArm.gameObject, 2);
            Kit.SetLayer(arms.OffArm.gameObject, 2);
            Kit.SetLayer(arms.Leg.gameObject, 2);
            return arms;
        }

        private static void V(Transform parent, string name, Mesh mesh, Material material, Vector3 position,
            Vector3 euler = default(Vector3))
        {
            GameObject part = Art.Part(parent, name, mesh, material, position, euler);
            part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
