using System.Collections.Generic;
using Dialect.Blackboards;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.Serialization;

namespace Dialect.Editor
{
    [FilePath("ProjectSettings/DialectSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    [NoAutoStaticsCleanup]
    public sealed class DialectProjectSettings : ScriptableSingleton<DialectProjectSettings>
    {
        public static event System.Action<bool> RuntimeDebugChanged;
        [SerializeField] List<DialectBlackboard> defaultBlackboards = new();
        [SerializeField, FormerlySerializedAs("visualizationEnabled")] bool runtimeDebugEnabled = true;

        public IReadOnlyList<DialectBlackboard> DefaultBlackboards => defaultBlackboards;
        public bool RuntimeDebugEnabled
        {
            get => runtimeDebugEnabled;
            set
            {
                if (runtimeDebugEnabled == value) return;
                runtimeDebugEnabled = value;
                SaveSettings();
            }
        }

        internal void SaveSettings()
        {
            Save(true);
            RuntimeDebugChanged?.Invoke(runtimeDebugEnabled);
        }
    }

    static class DialectSettingsProvider
    {
        [SettingsProvider]
        public static SettingsProvider Create() => new("Project/Dialect", SettingsScope.Project)
        {
            label = "Dialect",
            guiHandler = _ =>
            {
                var settings = DialectProjectSettings.instance;
                var serialized = new SerializedObject(settings);
                serialized.Update();
                EditorGUILayout.PropertyField(serialized.FindProperty("defaultBlackboards"), new GUIContent("Default Blackboards"), true);
                EditorGUILayout.PropertyField(serialized.FindProperty("runtimeDebugEnabled"), new GUIContent("Runtime Debug"));
                if (serialized.ApplyModifiedProperties()) settings.SaveSettings();
                EditorGUILayout.HelpBox("Default blackboards are linked only to newly created graphs.", MessageType.Info);
            },
            keywords = new HashSet<string> { "Dialect", "Blackboard", "Dialogue", "Runtime Debug" }
        };
    }
}
