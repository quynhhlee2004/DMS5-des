
using UnityEngine;
using TMPro;

public class BasketCollect : MonoBehaviour
{
    public TMP_Text scoreText;
    public string playerLabel = "Score";

    [Header("Score Settings")]
    public int coinPoints = 10;
    public int bombPenalty = 20;
    public int maxScore = 100;

    private int score = 0;
    private static bool roundOver = false;

    void Start()
    {
        score = 0;
        roundOver = false;
        Time.timeScale = 1f;

        UpdateScore();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (roundOver)
            return;

        if (other.CompareTag("Coin"))
        {
            score += coinPoints;
        }
        else if (other.CompareTag("Bomb"))
        {
            score -= bombPenalty;

            BasketDamageEffect damageEffect =
        GetComponent<BasketDamageEffect>();

    if (damageEffect != null)
    {
        damageEffect.TakeDamage();
    }
        }
        
        else
        {
            return;
        }

        score = Mathf.Clamp(score, 0, maxScore);

        other.gameObject.SetActive(false);
        Destroy(other.gameObject);

        UpdateScore();

        if (score >= maxScore)
        {
            WinRound();
        }
    }

    void UpdateScore()
    {
        if (scoreText != null)
        {
            scoreText.text = playerLabel + ": " + score;
        }
    }

    void WinRound()
    {
        roundOver = true;

        if (scoreText != null)
        {
            scoreText.text =
                playerLabel + ": " + score + " - WIN!";
        }

        Debug.Log(playerLabel + " WINS!");

        Time.timeScale = 0f;
    }
}
