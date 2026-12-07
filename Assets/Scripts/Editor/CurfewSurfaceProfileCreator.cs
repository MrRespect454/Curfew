using UnityEditor;
using UnityEngine;

/// <summary>
/// Автосоздание профилей поверхностей в Assets/Data/Surfaces/.
/// Повторный запуск не плодит дубликаты: существующие ассеты обновляются.
/// </summary>
public static class CurfewSurfaceProfileCreator
{
    private const string RootFolder = "Assets/Data";
    private const string SurfacesFolder = "Assets/Data/Surfaces";

    private struct SurfacePreset
    {
        public string AssetName;
        public SurfaceType Type;
        public float QuietRadius;
        public float LoudRadius;
        public float CreakChance;
        public float CreakRadius;
        public float SpeedMultiplier;
        public float Acceleration;
        public bool Slippery;
    }

    // Таблица из ARCHITECTURE.md §2.2.
    private static readonly SurfacePreset[] Presets =
    {
        new SurfacePreset
        {
            AssetName = "Carpet", Type = SurfaceType.Carpet,
            QuietRadius = 1.5f, LoudRadius = 4f,
            SpeedMultiplier = 1f, Acceleration = 60f
        },
        new SurfacePreset
        {
            AssetName = "Linoleum", Type = SurfaceType.Linoleum,
            QuietRadius = 1.5f, LoudRadius = 4f,
            SpeedMultiplier = 1f, Acceleration = 60f
        },
        new SurfacePreset
        {
            AssetName = "Parquet", Type = SurfaceType.Parquet,
            QuietRadius = 3.5f, LoudRadius = 8f,
            CreakChance = 0.15f, CreakRadius = 10f,
            SpeedMultiplier = 1f, Acceleration = 60f
        },
        new SurfacePreset
        {
            AssetName = "WetTile", Type = SurfaceType.WetTile,
            QuietRadius = 2f, LoudRadius = 6f,
            SpeedMultiplier = 0.9f, Acceleration = 18f, Slippery = true
        },
        new SurfacePreset
        {
            AssetName = "DryTile", Type = SurfaceType.DryTile,
            QuietRadius = 2.5f, LoudRadius = 5.5f,
            SpeedMultiplier = 1f, Acceleration = 60f
        }
    };

    [MenuItem("Tools/CURFEW/Create Surface Profiles")]
    public static void CreateSurfaceProfiles()
    {
        EnsureFolders();

        int created = 0;
        int updated = 0;

        for (int i = 0; i < Presets.Length; i++)
        {
            SurfacePreset preset = Presets[i];
            string assetPath = $"{SurfacesFolder}/{preset.AssetName}.asset";
            SurfaceProfile profile = AssetDatabase.LoadAssetAtPath<SurfaceProfile>(assetPath);
            bool isNew = profile == null;

            if (isNew)
            {
                profile = ScriptableObject.CreateInstance<SurfaceProfile>();
                AssetDatabase.CreateAsset(profile, assetPath);
            }

            ApplyPreset(profile, preset);
            EditorUtility.SetDirty(profile);

            if (isNew)
            {
                created++;
            }
            else
            {
                updated++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"[CURFEW] Профили поверхностей: создано {created}, обновлено {updated}. Папка: {SurfacesFolder}");
    }

    private static void ApplyPreset(SurfaceProfile profile, SurfacePreset preset)
    {
        SerializedObject serialized = new SerializedObject(profile);

        serialized.FindProperty("surfaceType").enumValueIndex = (int)preset.Type;
        serialized.FindProperty("quietRadius").floatValue = preset.QuietRadius;
        serialized.FindProperty("loudRadius").floatValue = preset.LoudRadius;
        serialized.FindProperty("creakChance").floatValue = preset.CreakChance;
        serialized.FindProperty("creakRadius").floatValue = preset.CreakRadius;
        serialized.FindProperty("creakCooldown").floatValue = 2f;
        serialized.FindProperty("speedMultiplier").floatValue = preset.SpeedMultiplier;
        serialized.FindProperty("acceleration").floatValue = preset.Acceleration;
        serialized.FindProperty("slippery").boolValue = preset.Slippery;

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(RootFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Data");
        }

        if (!AssetDatabase.IsValidFolder(SurfacesFolder))
        {
            AssetDatabase.CreateFolder(RootFolder, "Surfaces");
        }
    }
}
