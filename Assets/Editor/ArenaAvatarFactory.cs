#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>Arte original generado una vez como assets editables: malla con pesos, huesos y clips.</summary>
public static class ArenaAvatarFactory
{
    const string Art = "Assets/Art";
    const string Meshes = Art + "/Meshes";
    const string Animations = Art + "/Animations";

    sealed class MeshParts
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<List<int>> triangles = new List<List<int>>();

        public MeshParts(int materials)
        {
            for (int i = 0; i < materials; i++) triangles.Add(new List<int>());
        }

        public void Ellipsoid(Vector3 center, Vector3 radius, int material, int bone,
            float pear = 0f, Quaternion? tilt = null)
        {
            const int rings = 12, segments = 18;
            int start = vertices.Count;
            Quaternion rotation = tilt ?? Quaternion.identity;
            for (int y = 0; y <= rings; y++)
            {
                float polar = Mathf.PI * y / rings;
                float h = Mathf.Cos(polar);
                float width = 1f - pear * h;
                for (int x = 0; x <= segments; x++)
                {
                    float around = 2f * Mathf.PI * x / segments;
                    Vector3 unit = new Vector3(Mathf.Sin(polar) * Mathf.Cos(around) * width,
                        h, Mathf.Sin(polar) * Mathf.Sin(around) * width);
                    vertices.Add(center + rotation * Vector3.Scale(unit, radius));
                    normals.Add((rotation * new Vector3(unit.x / radius.x,
                        unit.y / radius.y, unit.z / radius.z)).normalized);
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                }
            }
            for (int y = 0; y < rings; y++)
            for (int x = 0; x < segments; x++)
            {
                int a = start + y * (segments + 1) + x;
                int b = a + segments + 1;
                triangles[material].Add(a); triangles[material].Add(a + 1); triangles[material].Add(b);
                triangles[material].Add(a + 1); triangles[material].Add(b + 1); triangles[material].Add(b);
            }
        }

        public void Box(Vector3 center, Vector3 size, int material, int bone)
        {
            Vector3 half = size * .5f;
            Vector3[] normalsForFaces = { Vector3.forward, Vector3.back, Vector3.right,
                Vector3.left, Vector3.up, Vector3.down };
            Vector3[,] corners = {
                { new Vector3(-1,-1,1), new Vector3(1,-1,1), new Vector3(1,1,1), new Vector3(-1,1,1) },
                { new Vector3(1,-1,-1), new Vector3(-1,-1,-1), new Vector3(-1,1,-1), new Vector3(1,1,-1) },
                { new Vector3(1,-1,1), new Vector3(1,-1,-1), new Vector3(1,1,-1), new Vector3(1,1,1) },
                { new Vector3(-1,-1,-1), new Vector3(-1,-1,1), new Vector3(-1,1,1), new Vector3(-1,1,-1) },
                { new Vector3(-1,1,1), new Vector3(1,1,1), new Vector3(1,1,-1), new Vector3(-1,1,-1) },
                { new Vector3(-1,-1,-1), new Vector3(1,-1,-1), new Vector3(1,-1,1), new Vector3(-1,-1,1) }
            };
            for (int face = 0; face < 6; face++)
            {
                int start = vertices.Count;
                for (int i = 0; i < 4; i++)
                {
                    vertices.Add(center + Vector3.Scale(corners[face, i], half));
                    normals.Add(normalsForFaces[face]);
                    weights.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1f });
                }
                triangles[material].Add(start);
                triangles[material].Add(start + 1);
                triangles[material].Add(start + 2);
                triangles[material].Add(start);
                triangles[material].Add(start + 2);
                triangles[material].Add(start + 3);
            }
        }

        public Mesh Make(string name, Transform[] bones, Transform renderer)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = System.Array.ConvertAll(bones,
                bone => bone.worldToLocalMatrix * renderer.localToWorldMatrix);
            mesh.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    static Transform Bone(Transform parent, string name, Vector3 position)
    {
        var child = new GameObject(name).transform;
        child.SetParent(parent, false);
        child.localPosition = position;
        child.gameObject.layer = 2;
        return child;
    }

    static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            // Mesh guarda sus buffers de vértices en memoria nativa: CopySerialized no los reemplaza.
            existing.Clear();
            existing.vertices = mesh.vertices;
            existing.normals = mesh.normals;
            existing.boneWeights = mesh.boneWeights;
            existing.bindposes = mesh.bindposes;
            existing.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++)
                existing.SetTriangles(mesh.GetTriangles(i), i);
            existing.RecalculateBounds();
            existing.name = mesh.name;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    public static GameObject Create(Transform parent, bool enemy, AnimatorController controller,
        out Transform gunPivot, out Transform muzzle, out ArenaAvatarMotion motion)
    {
        var root = new GameObject(enemy ? "Coralin - rig original" : "Nimbo - rig original");
        root.transform.SetParent(parent, false);
        root.layer = 2;
        Transform rig = Bone(root.transform, "Rig", Vector3.zero);
        Transform hips = Bone(rig, "Hips", new Vector3(0f, .84f, 0f));
        Transform spine = Bone(hips, "Spine", new Vector3(0f, .25f, 0f));
        Transform head = Bone(spine, "Head", new Vector3(0f, .43f, .015f));
        Transform aim = Bone(spine, "AimPivot", new Vector3(0f, -.02f, .03f));
        Transform leftArm = Bone(aim, "ArmL", new Vector3(-.49f, -.13f, .05f));
        Transform leftHand = Bone(leftArm, "HandL", new Vector3(.31f, .02f, .60f));
        Transform rightArm = Bone(aim, "ArmR", new Vector3(.49f, -.13f, .05f));
        Transform rightHand = Bone(rightArm, "HandR", new Vector3(-.06f, .02f, .50f));
        Transform leftLeg = Bone(hips, "LegL", new Vector3(-.27f, -.43f, 0f));
        Transform leftFoot = Bone(leftLeg, "FootL", new Vector3(0f, -.28f, .15f));
        Transform rightLeg = Bone(hips, "LegR", new Vector3(.27f, -.43f, 0f));
        Transform rightFoot = Bone(rightLeg, "FootR", new Vector3(0f, -.28f, .15f));
        Transform[] bones = { hips, spine, head, aim, leftArm, leftHand, rightArm,
            rightHand, leftLeg, leftFoot, rightLeg, rightFoot };

        var skin = Bone(root.transform, "Skin", Vector3.zero);
        var parts = new MeshParts(7);
        // Una misma silueta blanda de leche/cacao; el casco original identifica el rol.
        parts.Ellipsoid(new Vector3(0f, .90f, 0f), new Vector3(.40f, .66f, .35f), 0, 0, .13f);
        parts.Ellipsoid(new Vector3(0f, .86f, .34f), new Vector3(.29f, .33f, .06f), 1, 0);
        parts.Ellipsoid(new Vector3(0f, 1.49f, .025f), new Vector3(.43f, .40f, .42f), 0, 2, .03f);
        parts.Ellipsoid(new Vector3(0f, 1.38f, .37f), new Vector3(.34f, .24f, .09f), 1, 2);
        parts.Ellipsoid(new Vector3(-.29f, 1.35f, .47f), new Vector3(.095f, .045f, .025f), 2, 2);
        parts.Ellipsoid(new Vector3(.29f, 1.35f, .47f), new Vector3(.095f, .045f, .025f), 2, 2);
        parts.Ellipsoid(new Vector3(-.17f, 1.53f, .48f), new Vector3(.066f, .095f, .045f), 3, 2);
        parts.Ellipsoid(new Vector3(.17f, 1.53f, .48f), new Vector3(.066f, .095f, .045f), 3, 2);
        parts.Ellipsoid(new Vector3(-.18f, 1.56f, .519f), new Vector3(.018f, .024f, .012f), 6, 2);
        parts.Ellipsoid(new Vector3(.16f, 1.56f, .519f), new Vector3(.018f, .024f, .012f), 6, 2);
        parts.Ellipsoid(new Vector3(0f, 1.35f, .49f), new Vector3(.037f, .026f, .019f), 3, 2);
        parts.Ellipsoid(new Vector3(0f, 1.28f, .46f), new Vector3(.10f, .018f, .018f), 3, 2);
        parts.Ellipsoid(new Vector3(0f, 1.73f, -.02f), new Vector3(.49f, .34f, .46f), 5, 2);
        parts.Ellipsoid(new Vector3(0f, 1.52f, .30f), new Vector3(.48f, .065f, .23f), 5, 2);
        parts.Ellipsoid(new Vector3(-.43f, 1.50f, -.02f), new Vector3(.060f, .12f, .12f), 5, 2);
        parts.Ellipsoid(new Vector3(.43f, 1.50f, -.02f), new Vector3(.060f, .12f, .12f), 5, 2);
        parts.Ellipsoid(new Vector3(0f, 1.92f, .38f), new Vector3(.055f, .045f, .025f), 6, 2);
        parts.Ellipsoid(new Vector3(-.50f, .91f, .23f), new Vector3(.15f, .28f, .17f), 0, 4, 0f, Quaternion.Euler(-28, 0, -12));
        parts.Ellipsoid(new Vector3(.50f, .91f, .23f), new Vector3(.15f, .28f, .17f), 0, 6, 0f, Quaternion.Euler(-28, 0, 12));
        parts.Ellipsoid(new Vector3(-.34f, .82f, .53f), new Vector3(.13f, .12f, .13f), 1, 5);
        parts.Ellipsoid(new Vector3(.33f, .82f, .49f), new Vector3(.13f, .12f, .13f), 1, 7);
        parts.Ellipsoid(new Vector3(-.25f, .42f, .01f), new Vector3(.18f, .29f, .19f), 0, 8);
        parts.Ellipsoid(new Vector3(.25f, .42f, .01f), new Vector3(.18f, .29f, .19f), 0, 10);
        parts.Ellipsoid(new Vector3(-.25f, .13f, .17f), new Vector3(.16f, .10f, .20f), 4, 9);
        parts.Ellipsoid(new Vector3(.25f, .13f, .17f), new Vector3(.16f, .10f, .20f), 4, 11);

        var mesh = SaveMesh(parts.Make(enemy ? "Coralin_Skinned" : "Nimbo_Skinned", bones, skin),
            Meshes + (enemy ? "/Coralin_Skinned.asset" : "/Nimbo_Skinned.asset"));
        var renderer = skin.gameObject.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        renderer.bones = bones;
        renderer.rootBone = hips;
        renderer.localBounds = new Bounds(new Vector3(0, 1f, 0), new Vector3(3f, 3f, 3f));
        renderer.sharedMaterials = enemy
            ? new[] { ArenaVisuals.Mat("coral_body", new Color(.43f,.25f,.20f)), ArenaVisuals.Mat("coral_face", new Color(.72f,.48f,.34f)),
                ArenaVisuals.Mat("cheek", new Color(1f,.49f,.53f)), ArenaVisuals.Mat("ink", ArenaVisuals.Navy),
                ArenaVisuals.Mat("coral_boot", new Color(.25f,.13f,.16f)), ArenaVisuals.Mat("coral_trim", new Color(.84f,.40f,.45f)),
                ArenaVisuals.Mat("eye_glint", Color.white) }
            : new[] { ArenaVisuals.Mat("nimbo_body", new Color(.95f,.93f,.90f)), ArenaVisuals.Mat("nimbo_face", new Color(.98f,.96f,.94f)),
                ArenaVisuals.Mat("cheek", new Color(1f,.49f,.53f)), ArenaVisuals.Mat("ink", ArenaVisuals.Navy),
                ArenaVisuals.Mat("nimbo_boot", new Color(.94f,.92f,.88f)), ArenaVisuals.Mat("nimbo_trim", new Color(.07f,.65f,.68f)),
                ArenaVisuals.Mat("eye_glint", Color.white) };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        CreateRifle(aim, out gunPivot, out muzzle);
        motion = null;
        if (!enemy)
        {
            motion = parent.gameObject.AddComponent<ArenaAvatarMotion>();
            motion.animator = animator;
            motion.aimPivot = aim;
            motion.hips = hips;
            motion.muzzle = muzzle;
        }
        return root;
    }

    public static void RefreshCharacterMeshes()
    {
        var temporary = new GameObject("AZ art refresh (temporary)");
        temporary.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            AnimatorController controller = CreateController();
            Create(temporary.transform, false, controller, out _, out _, out _);
            Create(temporary.transform, true, controller, out _, out _, out _);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(temporary); }
    }

    static void CreateRifle(Transform parent, out Transform pivot, out Transform muzzle)
    {
        pivot = Bone(parent, "Rifle - pivot", new Vector3(.64f, -.02f, .60f));
        var parts = new MeshParts(3);
        // Perfil angular de rifle compacto; culata, cajón, cargador y cañón son piezas separadas.
        parts.Box(new Vector3(0f, -.01f, .21f), new Vector3(.24f, .18f, .55f), 0, 0);
        parts.Box(new Vector3(0f, -.05f, -.22f), new Vector3(.18f, .15f, .39f), 1, 0);
        parts.Box(new Vector3(0f, .11f, .20f), new Vector3(.19f, .06f, .42f), 1, 0);
        parts.Box(new Vector3(0f, -.20f, .10f), new Vector3(.10f, .29f, .14f), 1, 0);
        parts.Box(new Vector3(0f, -.22f, .39f), new Vector3(.14f, .27f, .17f), 1, 0);
        parts.Box(new Vector3(0f, .01f, .62f), new Vector3(.13f, .15f, .35f), 0, 0);
        parts.Box(new Vector3(0f, .02f, .88f), new Vector3(.065f, .065f, .32f), 1, 0);
        parts.Box(new Vector3(0f, .02f, 1.02f), new Vector3(.12f, .10f, .08f), 1, 0);
        parts.Box(new Vector3(0f, .18f, .11f), new Vector3(.08f, .09f, .08f), 1, 0);
        parts.Box(new Vector3(0f, .13f, .78f), new Vector3(.04f, .11f, .055f), 1, 0);
        parts.Box(new Vector3(.13f, .03f, .24f), new Vector3(.025f, .09f, .19f), 2, 0);
        var mesh = SaveMesh(parts.Make("Rifle_Original", new[] { pivot }, pivot), Meshes + "/Rifle_Original.asset");
        var shape = Bone(pivot, "Rifle mesh", Vector3.zero);
        var filter = shape.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = shape.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { ArenaVisuals.Mat("rifle_navy", new Color(.19f,.21f,.22f), .28f),
            ArenaVisuals.Mat("rifle_gold", new Color(.07f,.08f,.09f), .20f),
            ArenaVisuals.Mat("rifle_cyan", new Color(.52f,.40f,.24f), .35f) };
        Bone(pivot, "RightHandGrip", new Vector3(-.20f, -.08f, -.02f));
        Bone(pivot, "LeftHandSupport", new Vector3(-.76f, -.08f, .12f));
        muzzle = Bone(pivot, "Muzzle", new Vector3(0f, .01f, 1.04f));
    }

    static AnimationClip NewClip(string name, float length, bool loop)
    {
        string path = Animations + "/" + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        var clip = existing != null ? existing : new AnimationClip { name = name };
        if (existing == null)
        {
            clip.legacy = false;
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
        var serialized = new SerializedObject(clip);
        var loopFlag = serialized.FindProperty("m_AnimationClipSettings.m_LoopTime");
        if (loopFlag != null) { loopFlag.boolValue = loop; serialized.ApplyModifiedPropertiesWithoutUndo(); }
        return clip;
    }

    static void Rotate(AnimationClip clip, string path, float duration, Vector3[] eulers)
    {
        var curves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
        for (int i = 0; i < eulers.Length; i++)
        {
            float t = duration * i / (eulers.Length - 1);
            Quaternion q = Quaternion.Euler(eulers[i]);
            curves[0].AddKey(t, q.x); curves[1].AddKey(t, q.y);
            curves[2].AddKey(t, q.z); curves[3].AddKey(t, q.w);
        }
        string[] names = { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
        for (int i = 0; i < 4; i++)
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), names[i]), curves[i]);
    }

    static void PositionY(AnimationClip clip, string path, float duration, params float[] values)
    {
        var keys = new Keyframe[values.Length];
        for (int i = 0; i < values.Length; i++) keys[i] = new Keyframe(duration * i / (values.Length - 1), values[i]);
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition.y"), new AnimationCurve(keys));
    }

    static Vector3[] Angles(params float[] x)
    {
        var result = new Vector3[x.Length];
        for (int i = 0; i < x.Length; i++) result[i] = new Vector3(x[i], 0f, 0f);
        return result;
    }

    static AnimationClip Gait(string name, float duration, float leg, float side, float hop)
    {
        var clip = NewClip(name, duration, true);
        const string l = "Rig/Hips/LegL", r = "Rig/Hips/LegR";
        Rotate(clip, l, duration, new[] { new Vector3(0,0,side), new Vector3(leg,0,side),
            new Vector3(0,0,side), new Vector3(-leg,0,side), new Vector3(0,0,side) });
        Rotate(clip, r, duration, new[] { new Vector3(0,0,side), new Vector3(-leg,0,side),
            new Vector3(0,0,side), new Vector3(leg,0,side), new Vector3(0,0,side) });
        PositionY(clip, "Rig/Hips", duration, .84f, .84f + hop, .84f, .84f + hop, .84f);
        Rotate(clip, "Rig/Hips/Spine", duration, new[] { new Vector3(0,0,0), new Vector3(2,0,-side*.55f),
            new Vector3(0,0,0), new Vector3(2,0,side*.55f), Vector3.zero });
        return clip;
    }

    static AnimationClip RefreshReloadClip()
    {
        var reload = NewClip("Reload", 1.55f, false);
        Rotate(reload, "Rig/Hips/Spine/AimPivot/ArmL", 1.55f, new[] {
            Vector3.zero, new Vector3(18f, 0f, -8f), new Vector3(39f, 0f, -28f),
            new Vector3(30f, 0f, -18f), Vector3.zero });
        Rotate(reload, "Rig/Hips/Spine/AimPivot/ArmR", 1.55f, new[] {
            Vector3.zero, new Vector3(10f, 0f, 8f), new Vector3(22f, 0f, 13f),
            new Vector3(8f, 0f, 4f), Vector3.zero });
        return reload;
    }

    public static AnimatorController CreateController()
    {
        const string path = Animations + "/Nimbo.controller";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (existing != null)
        {
            foreach (string name in new[] { "Idle_Breathe", "Walk_Forward", "Run_Forward",
                "Strafe_Left", "Strafe_Right", "Run_Backward", "Aim_Hold", "Airborne" })
                NewClip(name, 1f, true);
            RefreshReloadClip();
            EnsureRollStates(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }
        var idle = NewClip("Idle_Breathe", 1.6f, true);
        PositionY(idle, "Rig/Hips", 1.6f, .84f, .86f, .84f);
        Rotate(idle, "Rig/Hips/Spine/Head", 1.6f, Angles(0, 3, 0));
        var walk = Gait("Walk_Forward", .72f, 29f, 0f, .055f);
        var run = Gait("Run_Forward", .50f, 42f, 0f, .09f);
        var left = Gait("Strafe_Left", .70f, 21f, -9f, .045f);
        var right = Gait("Strafe_Right", .70f, 21f, 9f, .045f);
        var back = Gait("Run_Backward", .78f, -25f, 0f, .042f);
        var jump = NewClip("Jump_Start", .18f, false);
        Rotate(jump, "Rig/Hips/LegL", .18f, Angles(0, -18));
        Rotate(jump, "Rig/Hips/LegR", .18f, Angles(0, -18));
        PositionY(jump, "Rig/Hips", .18f, .84f, .92f);
        var air = NewClip("Airborne", .4f, true);
        Rotate(air, "Rig/Hips/LegL", .4f, Angles(-12, 12, -12));
        Rotate(air, "Rig/Hips/LegR", .4f, Angles(12, -12, 12));
        var land = NewClip("Land", .23f, false);
        PositionY(land, "Rig/Hips", .23f, .84f, .70f, .84f);
        Rotate(land, "Rig/Hips/LegL", .23f, Angles(0, 20, 0));
        Rotate(land, "Rig/Hips/LegR", .23f, Angles(0, 20, 0));
        var aim = NewClip("Aim_Hold", .35f, true);
        Rotate(aim, "Rig/Hips/Spine/AimPivot/ArmL", .35f, Angles(0, 0));
        Rotate(aim, "Rig/Hips/Spine/AimPivot/ArmR", .35f, Angles(0, 0));
        var shoot = NewClip("Shoot", .15f, false);
        Rotate(shoot, "Rig/Hips/Spine/AimPivot/ArmL", .15f, Angles(0, -13, 0));
        Rotate(shoot, "Rig/Hips/Spine/AimPivot/ArmR", .15f, Angles(0, -16, 0));
        var reload = RefreshReloadClip();

        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Reload", AnimatorControllerParameterType.Trigger);
        var baseSm = controller.layers[0].stateMachine;
        var locomotion = baseSm.AddState("Locomotion");
        var tree = new BlendTree { name = "Move 2D", blendType = BlendTreeType.FreeformCartesian2D,
            blendParameter = "MoveX", blendParameterY = "MoveY", useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(tree, controller);
        tree.AddChild(idle, new Vector2(0, 0));
        tree.AddChild(walk, new Vector2(0, .70f));
        tree.AddChild(run, new Vector2(0, 1f));
        tree.AddChild(back, new Vector2(0, -.75f));
        tree.AddChild(left, new Vector2(-.78f, 0));
        tree.AddChild(right, new Vector2(.78f, 0));
        locomotion.motion = tree;
        baseSm.defaultState = locomotion;
        var jumpState = baseSm.AddState("JumpStart"); jumpState.motion = jump;
        var airState = baseSm.AddState("Airborne"); airState.motion = air;
        var landState = baseSm.AddState("Land"); landState.motion = land;
        var toJump = locomotion.AddTransition(jumpState);
        toJump.hasExitTime = false; toJump.duration = .04f; toJump.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
        var toAir = jumpState.AddTransition(airState);
        toAir.hasExitTime = true; toAir.exitTime = .85f; toAir.duration = .05f;
        var toLand = airState.AddTransition(landState);
        toLand.hasExitTime = false; toLand.duration = .06f; toLand.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        var toMove = landState.AddTransition(locomotion);
        toMove.hasExitTime = true; toMove.exitTime = .85f; toMove.duration = .07f;

        var mask = new AvatarMask { name = "Arms and hands" };
        // En rigs Generic el mask se define con rutas de transform precisas.
        string[] paths = { "Rig", "Rig/Hips", "Rig/Hips/Spine", "Rig/Hips/Spine/AimPivot",
            "Rig/Hips/Spine/AimPivot/ArmL", "Rig/Hips/Spine/AimPivot/ArmL/HandL",
            "Rig/Hips/Spine/AimPivot/ArmR", "Rig/Hips/Spine/AimPivot/ArmR/HandR" };
        mask.transformCount = paths.Length;
        for (int i = 0; i < paths.Length; i++) { mask.SetTransformPath(i, paths[i]); mask.SetTransformActive(i, i >= 4); }
        AssetDatabase.CreateAsset(mask, Animations + "/Arms.mask");
        var upperSm = new AnimatorStateMachine { name = "Upper body" };
        AssetDatabase.AddObjectToAsset(upperSm, controller);
        var upperIdle = upperSm.AddState("Aim"); upperIdle.motion = aim;
        upperSm.defaultState = upperIdle;
        var fireState = upperSm.AddState("Shoot"); fireState.motion = shoot;
        var reloadState = upperSm.AddState("Reload"); reloadState.motion = reload;
        var fireTransition = upperIdle.AddTransition(fireState);
        fireTransition.hasExitTime = false; fireTransition.duration = 0f;
        fireTransition.AddCondition(AnimatorConditionMode.If, 0f, "Fire");
        var fireBack = fireState.AddTransition(upperIdle);
        fireBack.hasExitTime = true; fireBack.exitTime = .92f; fireBack.duration = .05f;
        var reloadTransition = upperIdle.AddTransition(reloadState);
        reloadTransition.hasExitTime = false; reloadTransition.duration = .05f;
        reloadTransition.AddCondition(AnimatorConditionMode.If, 0f, "Reload");
        var reloadBack = reloadState.AddTransition(upperIdle);
        reloadBack.hasExitTime = true; reloadBack.exitTime = .95f; reloadBack.duration = .08f;
        var layers = new List<AnimatorControllerLayer>(controller.layers) {
            new AnimatorControllerLayer { name = "Arms", avatarMask = mask, blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 1f, stateMachine = upperSm } };
        controller.layers = layers.ToArray();
        EnsureRollStates(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    static AnimatorState FindState(AnimatorStateMachine machine, string name)
    {
        foreach (var child in machine.states)
            if (child.state.name == name) return child.state;
        return null;
    }

    static void EnsureRollStates(AnimatorController controller)
    {
        bool hasRolling = false;
        foreach (var parameter in controller.parameters)
            if (parameter.name == "Rolling") hasRolling = true;
        if (!hasRolling) controller.AddParameter("Rolling", AnimatorControllerParameterType.Bool);

        var begin = NewClip("RollStart", .20f, false);
        Rotate(begin, "Rig/Hips/LegL", .20f, Angles(0, -42));
        Rotate(begin, "Rig/Hips/LegR", .20f, Angles(0, -42));
        Rotate(begin, "Rig/Hips/Spine/AimPivot/ArmL", .20f, Angles(0, 46));
        Rotate(begin, "Rig/Hips/Spine/AimPivot/ArmR", .20f, Angles(0, 46));
        var loop = NewClip("Rolling", .42f, true);
        Rotate(loop, "Rig/Hips/LegL", .42f, Angles(-42, -48, -42));
        Rotate(loop, "Rig/Hips/LegR", .42f, Angles(-42, -48, -42));
        Rotate(loop, "Rig/Hips/Spine/AimPivot/ArmL", .42f, Angles(46, 52, 46));
        Rotate(loop, "Rig/Hips/Spine/AimPivot/ArmR", .42f, Angles(46, 52, 46));
        var end = NewClip("RollEnd", .23f, false);
        Rotate(end, "Rig/Hips/LegL", .23f, Angles(-42, 0));
        Rotate(end, "Rig/Hips/LegR", .23f, Angles(-42, 0));
        Rotate(end, "Rig/Hips/Spine/AimPivot/ArmL", .23f, Angles(46, 0));
        Rotate(end, "Rig/Hips/Spine/AimPivot/ArmR", .23f, Angles(46, 0));

        var machine = controller.layers[0].stateMachine;
        if (FindState(machine, "RollStart") != null) { AssetDatabase.SaveAssets(); return; }
        var locomotion = FindState(machine, "Locomotion");
        var rollStart = machine.AddState("RollStart"); rollStart.motion = begin;
        var rolling = machine.AddState("Rolling"); rolling.motion = loop;
        var rollEnd = machine.AddState("RollEnd"); rollEnd.motion = end;
        var enter = locomotion.AddTransition(rollStart);
        enter.hasExitTime = false; enter.duration = .08f;
        enter.AddCondition(AnimatorConditionMode.If, 0f, "Rolling");
        var afterStart = rollStart.AddTransition(rolling);
        afterStart.hasExitTime = true; afterStart.exitTime = .90f; afterStart.duration = .04f;
        var exit = rolling.AddTransition(rollEnd);
        exit.hasExitTime = false; exit.duration = .04f;
        exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Rolling");
        var done = rollEnd.AddTransition(locomotion);
        done.hasExitTime = true; done.exitTime = .90f; done.duration = .06f;
        AssetDatabase.SaveAssets();
    }
}
#endif
