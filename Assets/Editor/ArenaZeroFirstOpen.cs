#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Configura automáticamente la escena y el render URP la primera vez que Unity importa el proyecto.
/// También se puede ejecutar desde el menú Arena Zero > Preparar proyecto.
/// </summary>
[InitializeOnLoad]
public static class ArenaZeroFirstOpen
{
    const string ScenePath = "Assets/Scenes/ARENA_ZERO_ALPHA.unity";
    const string PipelinePath = "Assets/Settings/ArenaZero_URP.asset";
    const string RendererPath = "Assets/Settings/ArenaZero_Renderer.asset";

    static ArenaZeroFirstOpen()
    {
        EditorApplication.delayCall += InstallOnce;
    }

    static void InstallOnce()
    {
        // No interrumpimos importaciones ni compilaciones.
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += InstallOnce;
            return;
        }
        try { PrepareProject(); }
        catch (System.Exception ex) { Debug.LogError("[ARENA ZERO] Error al preparar: " + ex); }
    }

    [MenuItem("Arena Zero/Preparar proyecto (URP + escena)")]
    public static void PrepareProject()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");

        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
        }

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
        if (pipeline == null)
        {
            pipeline = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var obj = new SerializedObject(pipeline);
            SerializedProperty list = obj.FindProperty("m_RendererDataList");
            if (list == null) throw new System.InvalidOperationException("No se encontró el campo URP renderer list.");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            obj.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(pipeline, PipelinePath);
        }

        if (GraphicsSettings.defaultRenderPipeline != pipeline)
            GraphicsSettings.defaultRenderPipeline = pipeline;
        if (QualitySettings.renderPipeline != pipeline)
            QualitySettings.renderPipeline = pipeline;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var note = new GameObject("ARENA ZERO - Mundo creado automáticamente al pulsar Play");
            note.transform.position = Vector3.zero;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length == 0)
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        AssetDatabase.SaveAssets();
        if (!EditorApplication.isPlaying && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            EditorSceneManager.OpenScene(ScenePath);
    }
}
#endif
