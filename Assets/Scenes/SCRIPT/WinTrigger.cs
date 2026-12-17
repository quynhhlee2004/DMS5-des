
using UnityEngine;

public class WinTrigger : MonoBehaviour
{
    [SerializeField] private GameObject winPanel;

    private bool hasWon = false;

    private void Start()
    {
        if (winPanel != null)
        {
            winPanel.SetActive(false);
        }
        else
        {
            Debug.LogError("Chua gan WinPanel vao WinTrigger!");
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasWon) return;

        CraneController crane =
            other.GetComponentInParent<CraneController>();

        if (crane == null && other.attachedRigidbody != null)
        {
            crane = other.attachedRigidbody
                .GetComponentInParent<CraneController>();
        }

        if (crane != null)
        {
            hasWon = true;

            Debug.Log("YOU WIN!");

            // Dung dieu khien con hac
            crane.enabled = false;

            // Hien man hinh YOU WIN
            if (winPanel != null)
            {
                winPanel.SetActive(true);
            }
            else
            {
                Debug.LogError("WinPanel chua duoc gan!");
            }
        }
    }
}
