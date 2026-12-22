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

        string path = target.name;
        Transform current = target.parent;
        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }

        return SceneManager.GetActiveScene().name + "/" + path;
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
