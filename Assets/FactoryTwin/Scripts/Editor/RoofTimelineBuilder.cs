using UnityEditor;
using UnityEngine;
using UnityEngine.Timeline;

/// <summary>Creates the roof-lift timeline from the animation that comes with the factory model.</summary>
public static class RoofTimelineBuilder
{
    private const string ModelPath = "Assets/FactoryTwin/Models/factory_.fbx";
    private const string Folder = "Assets/FactoryTwin/Resources/Timelines";
    private const string TimelinePath = Folder + "/RoofLift.playable";

    [MenuItem("Tools/Factory/Create Roof Timeline")]
    public static void Create()
    {
        AnimationClip clip = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
            if (asset is AnimationClip candidate && candidate.name == "Roof Open")
                clip = candidate;
        if (clip == null)
        {
            Debug.LogError($"No 'Roof Open' animation in {ModelPath}.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/FactoryTwin/Resources", "Timelines");
        AssetDatabase.DeleteAsset(TimelinePath);
        var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, TimelinePath);

        var track = timeline.CreateTrack<AnimationTrack>(null, "Roof lift");
        // Keep the building where the scene has it.
        track.trackOffset = TrackOffset.ApplySceneOffsets;
        TimelineClip entry = track.CreateClip(clip);
        entry.start = 0;
        entry.duration = clip.length;
        entry.displayName = "Roof Open";
        ((AnimationPlayableAsset)entry.asset).removeStartOffset = false;

        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();
        Debug.Log($"Created {TimelinePath} ({timeline.duration:0.00} s).");
    }
}
