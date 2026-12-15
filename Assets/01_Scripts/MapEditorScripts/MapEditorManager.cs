using System;
using System.Linq;
using System.Threading.Tasks;
using FlipFriends.Maps;
using FlipFriends.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MapEditorManager : MonoBehaviour
{
    private const string MainSceneName = "Main";

    public static MapEditorManager instance;

    public MapEditorPalette palette;

    public MapData CurrentMapData { get; private set; }
    public string SelectedPrefabID { get; private set; }
    public event Action MapDataChanged;

    private string currentFileName;
    private bool isStartingTestPlay;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Debug.LogWarning($"중복 MapEditorManager를 제거합니다: {name}");
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (!TryRestoreDraft())
        {
            NewMap("새 맵");
            AddStarterExample();
        }
    }

    private void Start()
    {
        // 표시 오브젝트는 ObjectPlacer가 Awake를 마친 뒤에 만들 수 있다.
        if (CurrentMapData != null && CurrentMapData.objects.Count > 0)
            ObjectPlacer.instance?.RebuildFromMapData(CurrentMapData);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void AddStarterExample()
    {
        if (CurrentMapData?.objects == null || CurrentMapData.objects.Count > 0) return;

        for (int x = -7; x <= 7; x++)
            AddStarterObject("terrain.ground.basic", new Vector3(x, -4f, 0f));

        AddStarterObject("essential.player_spawn", new Vector3(-6f, -3f, 0f));
        AddStarterObject("essential.finish", new Vector3(6f, -3f, 0f));
        AddStarterObject("terrain.ground.basic", new Vector3(-3f, -1f, 0f));
        AddStarterObject("terrain.ground.basic", new Vector3(-2f, -1f, 0f));
        AddStarterObject("terrain.ground.basic", new Vector3(-1f, -1f, 0f));
        AddStarterObject("terrain.rope", new Vector3(0f, 0f, 0f));
        AddStarterObject("interactive.box", new Vector3(-2f, 0f, 0f));
        AddStarterObject("terrain.ground.basic", new Vector3(2f, 1f, 0f));
        AddStarterObject("terrain.ground.basic", new Vector3(3f, 1f, 0f));
    }

    private void AddStarterObject(string prefabId, Vector3 position)
    {
        CurrentMapData.objects.Add(new PlacedObjectData(prefabId, position, 0f, Vector3.one));
    }

    public bool NewMap(string mapName)
    {
        if (!TrySetMapName(mapName, out string normalizedName)) return false;

        ObjectPlacer.instance?.ResetTransientState();
        CurrentMapData = new MapData(normalizedName, GetAuthorName());
        CurrentMapData.mapId = MapDataRepository.CreateUniqueMapId();
        currentFileName = null;
        MapDataChanged?.Invoke();
        return true;
    }

    public bool SetMapName(string mapName)
    {
        if (!TrySetMapName(mapName, out string normalizedName)) return false;
        if (CurrentMapData == null)
        {
            Debug.LogWarning("이름을 변경할 현재 맵 데이터가 없습니다.", this);
            return false;
        }

        CurrentMapData.mapName = normalizedName;
        return true;
    }

    public void SelectPrefab(string prefabID)
    {
        SelectedPrefabID = prefabID;
    }

    public void AddObject(PlacedObjectData data)
    {
        if (CurrentMapData?.objects == null || data == null) return;

        CurrentMapData.objects.Add(data);
        MapDataChanged?.Invoke();
    }

    public void RemoveObject(PlacedObjectData data)
    {
        if (CurrentMapData?.objects?.Remove(data) != true) return;

        MapDataChanged?.Invoke();
    }

    // 놓인 장치의 설정만 바뀌었을 때 검증 표시와 경계를 다시 계산하게 한다.
    public void NotifyObjectChanged() => MapDataChanged?.Invoke();

    public bool SaveMap(
        bool replaceExistingFile,
        out MapSaveResult result)
    {
        if (CurrentMapData == null)
        {
            Debug.LogWarning("저장할 현재 맵 데이터가 없습니다.", this);
            result = MapSaveResult.Failure(
                MapSaveFailureKind.MissingData,
                "저장할 현재 맵 데이터가 없습니다.");
            return false;
        }

        if (CurrentMapData.objects.Any(item => QuantumMapConverter.IsSlope(item?.prefabID)))
        {
            try
            {
                QuantumMapConverter.Convert(CurrentMapData, palette);
            }
            catch (InvalidOperationException error)
            {
                result = MapSaveResult.Failure(MapSaveFailureKind.InvalidGeometry, error.Message);
                return false;
            }
        }

        bool saved = currentFileName == null
            ? MapDataRepository.TryCreate(
                CurrentMapData,
                replaceExistingFile,
                out result)
            : MapDataRepository.TryUpdate(
                currentFileName,
                CurrentMapData,
                out result);
        if (!saved) return false;

        currentFileName = CurrentMapData.mapName;
        Debug.Log($"맵 저장 완료: {CurrentMapData.mapName}");
        return true;
    }

    public MapValidationReport ValidateCurrentMap()
    {
        var validator = new MapDataValidator(palette);
        return validator.Validate(CurrentMapData);
    }

    public bool CanStartTestPlay(out MapValidationReport report)
    {
        report = ValidateCurrentMap();
        return report.CanStartPlay;
    }

    public async Task<string> StartTestPlayAsync()
    {
        if (isStartingTestPlay) return null;
        if (!CanStartTestPlay(out MapValidationReport _))
            return "플레이 가능성 검증 오류를 먼저 해결하세요.";

        var flow = QuantumGameFlow.Instance;
        if (flow == null)
            return "Main 씬에서 맵 에디터로 들어와야 테스트 플레이할 수 있습니다.";
        if (flow.IsBusy)
            return "Quantum 세션을 시작하거나 정리하는 중입니다.";

        isStartingTestPlay = true;
        try
        {
            var snapshot = JsonUtility.FromJson<MapData>(JsonUtility.ToJson(CurrentMapData));
            var conversion = QuantumMapConverter.Convert(snapshot, palette, enableRespawn: true);
            ObjectPlacer.instance?.ResetTransientState();
            MapEditorDraftStore.Store(snapshot, currentFileName);
            await flow.StartEditorTestAsync(conversion, gameObject.scene.path);
            return flow.State == QuantumGameState.Failed ? flow.Message : null;
        }
        catch (InvalidOperationException error)
        {
            Debug.LogWarning(error.Message, this);
            return error.Message;
        }
        finally
        {
            isStartingTestPlay = false;
        }
    }

    public void LoadMap(string mapName)
    {
        MapData loaded = MapDataRepository.Load(mapName);
        if (loaded == null) return;

        ObjectPlacer.instance?.ResetTransientState();
        CurrentMapData = loaded;
        currentFileName = mapName;
        ObjectPlacer.instance?.RebuildFromMapData(loaded);
        MapDataChanged?.Invoke();
    }

    public void ReturnToMain()
    {
        if (isStartingTestPlay) return;
        ObjectPlacer.instance?.ResetTransientState();
        if (!Application.CanStreamedLevelBeLoaded(MainSceneName))
        {
            Debug.LogError($"메인 씬을 불러올 수 없습니다. Build Settings에서 '{MainSceneName}' 씬이 활성화되어 있는지 확인하세요.", this);
            return;
        }

        SceneManager.LoadScene(MainSceneName);
    }

    private bool TryRestoreDraft()
    {
        if (!MapEditorDraftStore.TryTake(out MapData draft, out string fileName))
            return false;

        CurrentMapData = draft;
        currentFileName = fileName;
        MapDataChanged?.Invoke();
        return true;
    }

    private string GetAuthorName()
    {
        // 제작자 정보를 유지하려면 Main 씬에서 생존한 Steam 이름을 우선 사용해야 한다.
        if (SteamLobbyService.Current != null && !string.IsNullOrEmpty(SteamLobbyService.Current.PlayerName))
            return SteamLobbyService.Current.PlayerName;
        return "Unknown";
    }

    private bool TrySetMapName(string mapName, out string normalizedName)
    {
        if (MapDataRepository.TryNormalizeMapName(
                mapName,
                out normalizedName,
                out string error))
            return true;

        Debug.LogWarning($"맵 이름을 사용할 수 없습니다: {error}", this);
        return false;
    }
}
