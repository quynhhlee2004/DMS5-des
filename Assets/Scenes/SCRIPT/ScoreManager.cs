
using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance;

    public static int TotalScore = 0;

    [SerializeField] private TMP_Text scoreText;

    private void Awake()
    {
        Instance = this;
        TotalScore = 0;
        UpdateScoreUI();
    }

    public static void AddScore(int points)
    {
        TotalScore += points;

        if (Instance != null)
        {
            Instance.UpdateScoreUI();
        }
    }

    public static void ResetScore()
    {
        TotalScore = 0;

        if (Instance != null)
        {
            Instance.UpdateScoreUI();
        }
    }

    private void UpdateScoreUI()
    {
        if (scoreText != null)
        {
            scoreText.text = TotalScore.ToString();
        }
    }
}
