using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SpaceAdventure.EditorTools
{
    /// <summary>
    /// One-click generator for the whole game (menu: Space Adventure > 1. Run Emergency Build).
    /// Creates layers, placeholder sprites, Animator, ScriptableObjects, prefabs and both scenes,
    /// so the project can be rebuilt from scratch at any time.
    /// </summary>
    public static partial class EmergencyBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenesFolder = Root + "/Scenes";
        private const string AnimFolder = Root + "/Art/Animations";
        private const string DataFolder = Root + "/Data";
        private const string PrefabFolder = Root + "/Prefabs";

        // Custom physics layers (written into ProjectSettings/TagManager.asset).
        public const int LayerGround = 6;
        public const int LayerHazard = 7;
        public const int LayerPickup = 8;
        public const int LayerPlayer = 9;
        public const int LayerEnemy = 10;

        [MenuItem("Space Adventure/1. Run Emergency Build (Generate All)")]
        public static void BuildAllMenu()
        {
            BuildAll();
        }

        [MenuItem("Space Adventure/Open MainMenu Scene")]
        public static void OpenMainMenuScene()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenesFolder + "/MainMenu.unity");
        }

        [MenuItem("Space Adventure/Open Gameplay Scene")]
        public static void OpenGameplayScene()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ScenesFolder + "/Gameplay.unity");
        }

        [MenuItem("Space Adventure/Delete Saved Progress (PlayerPrefs)")]
        public static void DeleteSavedProgress()
        {
            PlayerPrefs.DeleteKey(SaveSystem.SaveKey);
            PlayerPrefs.Save();
            Debug.Log("[Space Adventure] Saved progress deleted.");
        }

        [MenuItem("Space Adventure/2. Build Windows Player (64-bit)")]
        public static void BuildWindowsFromMenu()
        {
            BuildWindowsPlayer();
        }

        /// <summary>Entry point for batch mode: -executeMethod SpaceAdventure.EditorTools.EmergencyBuilder.BuildWindowsBatch</summary>
        public static void BuildWindowsBatch()
        {
            try
            {
                bool ok = BuildWindowsPlayer();
                if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
            }
            catch (Exception exception)
            {
                Debug.LogError("[EmergencyBuilder] Player build FAILED: " + exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static bool BuildWindowsPlayer()
        {
            string output = "Builds/Windows/NebulaAscent.exe";
            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = new[]
            {
                ScenesFolder + "/MainMenu.unity",
                ScenesFolder + "/Gameplay.unity"
            };
            options.locationPathName = output;
            options.target = BuildTarget.StandaloneWindows64;
            options.options = BuildOptions.None;

            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[EmergencyBuilder] Player build result: " + report.summary.result +
                " | size MB: " + (report.summary.totalSize / (1024f * 1024f)).ToString("0.0") +
                " | errors: " + report.summary.totalErrors +
                " | output: " + output);
            return report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
        }

        /// <summary>Entry point for Unity batch mode: -executeMethod SpaceAdventure.EditorTools.EmergencyBuilder.BuildAllBatch</summary>
        public static void BuildAllBatch()
        {
            try
            {
                BuildAll();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("[EmergencyBuilder] FAILED: " + exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void BuildAll()
        {
            try
            {
                EnsureFolders();
                SetupLayers();
                PlaceholderArt.WriteAll();
                PlaceholderArt.ConfigureImporters();
                Dictionary<string, Sprite> sprites = PlaceholderArt.LoadSprites();
                AnimatorController controller = BuildPlayerAnimator(sprites);
                GameDatabase database = BuildDataAssets(sprites);
                BuildPrefabs(database, sprites, controller);
                BuildScenes(database);
                AudioAssetGenerator.GenerateAll();
                AssetDatabase.SaveAssets();

                // Saving scenes can reimport touched assets, which replaces the in-memory instance.
                // Reload the database from disk before the final save so we never touch a stale reference.
                GameDatabase savedDatabase = AssetDatabase.LoadAssetAtPath<GameDatabase>(DataFolder + "/GameDatabase.asset");
                if (savedDatabase != null) EditorUtility.SetDirty(savedDatabase);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[EmergencyBuilder] Build complete. Open Assets/_Project/Scenes/MainMenu.unity and press Play.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[EmergencyBuilder] FAILED: " + exception);
                throw;
            }
        }

        // ---------------- folders and layers ----------------

        private static void EnsureFolderPath(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolderPath(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void EnsureFolders()
        {
            EnsureFolderPath(Root);
            EnsureFolderPath(Root + "/Art");
            EnsureFolderPath(Root + "/Art/Generated");
            EnsureFolderPath(Root + "/Art/Animations");
            EnsureFolderPath(DataFolder);
            EnsureFolderPath(DataFolder + "/Levels");
            EnsureFolderPath(DataFolder + "/Upgrades");
            EnsureFolderPath(DataFolder + "/Jetpacks");
            EnsureFolderPath(PrefabFolder);
            EnsureFolderPath(ScenesFolder);
            EnsureFolderPath(Root + "/Settings");
        }

        private static void SetupLayers()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[EmergencyBuilder] TagManager.asset not found; layers not configured.");
                return;
            }
            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null || !layers.isArray) return;

            string[] names = { "Ground", "Hazard", "Pickup", "Player", "Enemy" };
            for (int i = 0; i < names.Length; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(6 + i);
                layer.stringValue = names[i];
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // ---------------- Player Animator (4 states) ----------------

        private static AnimationClip BuildClip(string name, Sprite[] frames, bool loop)
        {
            string path = AnimFolder + "/" + name + ".anim";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

            AnimationClip clip = new AnimationClip();
            clip.frameRate = 4f;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;

            EditorCurveBinding binding = new EditorCurveBinding();
            binding.path = "";
            binding.type = typeof(SpriteRenderer);
            binding.propertyName = "m_Sprite";

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / 4f, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static AnimatorStateTransition AddTransition(AnimatorState from, AnimatorState to, float duration)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.exitTime = 0f;
            transition.duration = duration;
            transition.hasFixedDuration = true;
            return transition;
        }

        private static AnimatorController BuildPlayerAnimator(Dictionary<string, Sprite> sprites)
        {
            AnimationClip idleClip = BuildClip("Player_Idle", new[] { sprites["player_idle_1"], sprites["player_idle_2"] }, true);
            AnimationClip thrustClip = BuildClip("Player_Thrust", new[] { sprites["player_thrust_1"], sprites["player_thrust_2"] }, true);
            AnimationClip fallClip = BuildClip("Player_Fall", new[] { sprites["player_fall_1"], sprites["player_fall_2"] }, true);
            AnimationClip hurtClip = BuildClip("Player_Hurt", new[] { sprites["player_hurt"] }, false);

            string path = AnimFolder + "/Player.controller";
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsThrusting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idle = machine.AddState("Idle", new Vector3(260, 0, 0));
            AnimatorState thrust = machine.AddState("Thrust", new Vector3(260, 130, 0));
            AnimatorState fall = machine.AddState("Fall", new Vector3(260, -130, 0));
            AnimatorState hurt = machine.AddState("Hurt", new Vector3(560, 0, 0));
            idle.motion = idleClip;
            thrust.motion = thrustClip;
            fall.motion = fallClip;
            hurt.motion = hurtClip;
            machine.defaultState = idle;

            // Idle -> Thrust / Fall
            AddTransition(idle, thrust, 0.02f).AddCondition(AnimatorConditionMode.If, 0f, "IsThrusting");
            AddTransition(idle, fall, 0.02f).AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            // Thrust -> Idle (stopped thrusting and on ground) / Fall (stopped thrusting in the air)
            AnimatorStateTransition thrustToIdle = AddTransition(thrust, idle, 0.02f);
            thrustToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsThrusting");
            thrustToIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            AnimatorStateTransition thrustToFall = AddTransition(thrust, fall, 0.02f);
            thrustToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsThrusting");
            thrustToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

            // Fall -> Thrust / Idle
            AddTransition(fall, thrust, 0.02f).AddCondition(AnimatorConditionMode.If, 0f, "IsThrusting");
            AddTransition(fall, idle, 0.02f).AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            // Hurt -> Idle after the clip, and Any State -> Hurt when the Hurt trigger fires
            AnimatorStateTransition hurtToIdle = AddTransition(hurt, idle, 0.02f);
            hurtToIdle.hasExitTime = true;
            hurtToIdle.exitTime = 0.8f;

            AnimatorStateTransition anyToHurt = machine.AddAnyStateTransition(hurt);
            anyToHurt.hasExitTime = false;
            anyToHurt.duration = 0f;
            anyToHurt.canTransitionToSelf = false;
            anyToHurt.AddCondition(AnimatorConditionMode.If, 0f, "Hurt");

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
