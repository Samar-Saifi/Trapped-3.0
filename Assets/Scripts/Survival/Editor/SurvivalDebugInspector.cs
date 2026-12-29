#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Survival
{
    [CustomEditor(typeof(GeneratorInteractable))]
    internal sealed class GeneratorRepairInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var generator = (GeneratorInteractable)target;
            if (!Application.isPlaying) return;
            EditorGUILayout.LabelField("Repair", $"{generator.State} ({generator.CompletedChecks}/{generator.CheckCount})");
            using (new EditorGUI.DisabledScope(generator.IsOperational))
                if (GUILayout.Button("Complete repair immediately")) generator.CompleteImmediately();
        }
    }

    [CustomEditor(typeof(SurvivalDebugController))]
    internal sealed class SurvivalDebugInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var preset = serializedObject.FindProperty("startingPreset");
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                EditorGUILayout.PropertyField(preset);
            if (Application.isPlaying)
            {
                var controller = (SurvivalDebugController)target;
                EditorGUILayout.LabelField("Completed preset", controller.CompletedPreset.ToString());
                using (new EditorGUI.DisabledScope(controller.Running))
                {
                    if (GUILayout.Button("Complete generator 1")) controller.CompleteOne();
                    if (GUILayout.Button("Complete generator 2")) controller.CompleteTwo();
                    if (GUILayout.Button("Complete generator 3")) controller.CompleteThree();
                    if (GUILayout.Button("Complete all generators")) controller.CompleteAll();
                }
            }
            else EditorGUILayout.HelpBox("Start Play Mode to apply the preset. Select Normal for a fresh run.", MessageType.Info);
            DrawPropertiesExcluding(serializedObject, "m_Script", "startingPreset");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
