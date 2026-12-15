using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FlipFriends.Maps
{
    // Main에서 고를 수 있는 공식 스테이지 목록. 배열 순서가 표시·선택 순서다.
    public sealed class QuantumOfficialStageCatalog : ScriptableObject
    {
        public const string ResourceName = "FlipFriendsOfficialStageCatalog";
        // 체험판 목록의 원본은 Resources 밖에 두어 본편 빌드에 들어가지 않게 하고, 체험판 빌드 때만 이 이름으로 넣는다.
        public const string DemoResourceName = "SlimeClimbDemoStageCatalog";
        public const string DemoAssetPath = "Assets/QuantumUser/DemoStages/" + DemoResourceName + ".asset";
        [SerializeField] private QuantumOfficialStageAsset[] stages = Array.Empty<QuantumOfficialStageAsset>();
        public IReadOnlyList<QuantumOfficialStageAsset> Stages => stages;

        public void Configure(QuantumOfficialStageAsset[] value) => stages = value ?? Array.Empty<QuantumOfficialStageAsset>();

        public static IReadOnlyList<QuantumOfficialStageAsset> LoadStages()
        {
            var catalog = LoadCatalog();
            if (catalog == null) return Array.Empty<QuantumOfficialStageAsset>();
            if (catalog.stages.Any(s => s == null) || catalog.stages.Select(s => s.StageId).Distinct(StringComparer.Ordinal).Count() != catalog.stages.Length)
                throw new InvalidOperationException("공식 스테이지 목록에 빈 항목이나 중복 ID가 있습니다.");
            return catalog.stages;
        }

        private static QuantumOfficialStageCatalog LoadCatalog()
        {
#if UNITY_EDITOR
            if (DemoBuild.IsActive)
                return UnityEditor.AssetDatabase.LoadAssetAtPath<QuantumOfficialStageCatalog>(DemoAssetPath);
#endif
            return Resources.Load<QuantumOfficialStageCatalog>(DemoBuild.IsActive ? DemoResourceName : ResourceName);
        }
    }
}
