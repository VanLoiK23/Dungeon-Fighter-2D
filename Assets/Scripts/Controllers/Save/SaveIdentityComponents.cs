using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-10000)]
public class EnemySaveIdentity : MonoBehaviour
{
    [SerializeField] private string enemyId;

    private void Awake()
    {
        EnsureId();
        ApplyDefeatedState();
    }

    public string EnemyId => enemyId;

    public void AssignId(string id)
    {
        enemyId = id;
        ApplyDefeatedState();
    }

    public void EnsureId()
    {
        if (!string.IsNullOrWhiteSpace(enemyId))
        {
            return;
        }

        enemyId = BuildHierarchyId(transform);
    }

    private void ApplyDefeatedState()
    {
        if (GameSaveManager.IsEnemyDefeated(enemyId))
        {
            gameObject.SetActive(false);
        }
    }

    public static string BuildHierarchyId(Transform target)
    {
        if (target == null)
        {
            return string.Empty;
        }

        string path = UniqueSegment(target);
        Transform current = target.parent;
        while (current != null)
        {
            path = UniqueSegment(current) + "/" + path;
            current = current.parent;
        }

        return SceneManager.GetActiveScene().name + "/" + path;
    }

    // Tên duy nhất: giữ nguyên (save cũ vẫn khớp). Trùng tên anh em: thêm #thứ_tự.
    private static string UniqueSegment(Transform t)
    {
        int index = 0;
        int sameName = 0;

        if (t.parent != null)
        {
            foreach (Transform sibling in t.parent)
            {
                if (sibling.name != t.name) continue;
                if (sibling == t) index = sameName;
                sameName++;
            }
        }
        else if (t.gameObject.scene.IsValid())
        {
            foreach (GameObject root in t.gameObject.scene.GetRootGameObjects())
            {
                if (root.name != t.name) continue;
                if (root.transform == t) index = sameName;
                sameName++;
            }
        }

        return sameName > 1 ? $"{t.name}#{index}" : t.name;
    }
}

[DefaultExecutionOrder(-10000)]
public class WorldItemSaveIdentity : MonoBehaviour
{
    [SerializeField] private string itemId;

    private void Awake()
    {
        EnsureId();
        if (GameSaveManager.IsItemCollected(itemId))
        {
            gameObject.SetActive(false);
        }
    }

    public string ItemId => itemId;

    public void EnsureId()
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            itemId = EnemySaveIdentity.BuildHierarchyId(transform);
        }
    }

    public void AssignId(string id)
    {
        itemId = id;
    }
}