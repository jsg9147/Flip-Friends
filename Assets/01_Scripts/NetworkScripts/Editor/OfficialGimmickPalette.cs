using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlipFriends.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

internal static class OfficialGimmickPalette
{
    internal const string Folder = "Assets/03_Prefabs/OfficialGimmicks";
    private const string LabelPrefix = "Gimmick-";

    internal static GameObject[] Load()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) return Array.Empty<GameObject>();
        return AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null).ToArray();
    }

    internal static string Label(GameObject prefab)
    {
        string label = AssetDatabase.GetLabels(prefab).FirstOrDefault(l => l.StartsWith(LabelPrefix, StringComparison.Ordinal));
        return label == null ? prefab.name : label.Substring(LabelPrefix.Length);
    }

    private static void Validate(GameObject obj)
    {
        QuantumOfficialStageWriter.ValidateComponents(obj, obj.name);
        if (obj.GetComponentInChildren<QuantumOfficialStage>(true) || obj.GetComponentInChildren<QuantumStageSpawnPoint>(true) ||
            obj.GetComponentsInChildren<Tilemap>(true).Any(m => m.CompareTag("Ground") && !m.GetComponent<QuantumStageTerrainToggle>()))
            throw new InvalidOperationException("맵 루트, 시작점, 기본 바닥은 기믹으로 등록할 수 없습니다.");
        var components = obj.GetComponentsInChildren<MonoBehaviour>(true);
        if (!components.Any(c => c.GetType().Name.StartsWith("QuantumStage", StringComparison.Ordinal)))
            throw new InvalidOperationException("공식 맵용 QuantumStage 작성 컴포넌트가 필요합니다.");
        foreach (var component in components)
        {
            var property = new SerializedObject(component).GetIterator();
            while (property.Next(true))
            {
                if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                var reference = property.objectReferenceValue;
                Transform target = reference is GameObject go ? go.transform : (reference as Component)?.transform;
                if (target && !target.IsChildOf(obj.transform))
                    throw new InvalidOperationException($"{component.name}의 {property.displayName} 대상 {target.name}도 함께 선택하세요.");
                if (reference == null && property.objectReferenceEntityIdValue != default)
                    throw new InvalidOperationException($"{component.name}의 {property.displayName} 참조가 누락되었습니다.");
            }
        }
    }

    internal static GameObject Save(GameObject root, Transform[] selection, string fileName, string label)
    {
        if (selection.Length == 0 || selection.Any(t => !t || t == root.transform || !t.IsChildOf(root.transform)))
            throw new InvalidOperationException("현재 맵에서 저장할 장치를 선택하세요.");
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Trim() != fileName ||
            fileName.Any(c => !(c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or ' ' or '-' or '_')))
            throw new InvalidOperationException("파일명은 영문, 숫자, 공백, - 또는 _로 입력하세요.");
        string path = $"{Folder}/{fileName}.prefab";
        if (File.Exists(path)) throw new InvalidOperationException($"이미 등록된 파일입니다. {fileName}");
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            // 전체를 한 번에 복제해야 별도로 선택한 버튼과 발판 사이의 직렬화 참조가 유지된다.
            var clone = (GameObject)Object.Instantiate(root, scene);
            var parts = selection.Distinct().Where(t => !selection.Any(other => other != t && t.IsChildOf(other)))
                .Select(t => FindCopy(root.transform, clone.transform, t)).ToArray();
            var template = parts.Length == 1 ? parts[0].gameObject : new GameObject(fileName);
            if (parts.Length == 1) template.transform.SetParent(null, true);
            else
            {
                SceneManager.MoveGameObjectToScene(template, scene);
                template.transform.position = parts[0].position;
                foreach (var part in parts) part.SetParent(template.transform, true);
            }
            template.name = fileName;
            template.transform.position = Vector3.zero;
            Validate(template);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/03_Prefabs", "OfficialGimmicks");
            var prefab = PrefabUtility.SaveAsPrefabAsset(template, path);
            if (!prefab) throw new IOException($"기믹 저장 실패 {path}");
            if (!string.IsNullOrWhiteSpace(label)) AssetDatabase.SetLabels(prefab, new[] { LabelPrefix + label.Trim() });
            return prefab;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static Transform FindCopy(Transform root, Transform clone, Transform original)
    {
        if (original == root) return clone;
        return FindCopy(root, clone, original.parent).GetChild(original.GetSiblingIndex());
    }

    internal static GameObject Place(GameObject root, GameObject prefab, Vector3 point)
    {
        if (!prefab) throw new InvalidOperationException("기믹을 다시 선택하세요.");
        Validate(prefab);
        var obj = Object.Instantiate(prefab, root.transform);
        try
        {
            obj.name = GameObjectUtility.GetUniqueNameForSibling(root.transform, prefab.name);
            obj.transform.position = point;
            AssignIds(root, obj);
            Undo.RegisterCreatedObjectUndo(obj, "공식 기믹 배치");
            return obj;
        }
        catch (Exception error)
        {
            Debug.LogException(error, prefab);
            Object.DestroyImmediate(obj);
            throw;
        }
    }

    private static void AssignIds(GameObject root, GameObject obj)
    {
        int next = root.GetComponentsInChildren<QuantumStageCheckpoint>(true)
            .Where(c => !c.transform.IsChildOf(obj.transform)).Select(c => c.CheckpointId).DefaultIfEmpty(0).Max();
        foreach (var checkpoint in obj.GetComponentsInChildren<QuantumStageCheckpoint>(true).OrderBy(c => c.CheckpointId))
        {
            var data = new SerializedObject(checkpoint);
            data.FindProperty("checkpointId").intValue = ++next;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // 같은 묶음 안의 연동은 유지하되 이전에 배치한 묶음과 그룹을 공유하지 않는다.
        var used = root.GetComponentsInChildren<QuantumStageTerrainToggle>(true)
            .Where(t => !t.transform.IsChildOf(obj.transform)).Select(t => t.Group)
            .Concat(root.GetComponentsInChildren<QuantumStageConveyor>(true)
                .Where(t => !t.transform.IsChildOf(obj.transform)).Select(t => t.Group)).ToHashSet();
        var groups = new Dictionary<string, string>();
        foreach (var component in obj.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component is not (QuantumStageTerrainToggle or QuantumStageConveyor)) continue;
            var data = new SerializedObject(component);
            var group = data.FindProperty("group");
            string original = group.stringValue;
            if (string.IsNullOrEmpty(original)) continue;
            if (!groups.TryGetValue(original, out string unique))
            {
                unique = original;
                int i = 1;
                while (!used.Add(unique)) unique = $"gimmick-{i++}";
                groups.Add(original, unique);
            }
            group.stringValue = unique;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
