using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;                           // requires TextMeshPro package

/// <summary>
/// SPINDOWN - Game Manager
/// Attach to a persistent GameObject. Wire up UI references in Inspector.
/// </summary>
public class GameManager : MonoBehaviour
{
    [Header("References")]
    public BikeController bike;

    [Header("UI")]
    public TextMeshProUGUI speedText;
    public TextMeshProUGUI distanceText;
    public TextMeshProUGUI spinText;
    public TextMeshProUGUI scoreText;
    public GameObject      gameOverPanel;
    public TextMeshProUGUI finalScoreText;
    public TextMeshProUGUI highScoreText;

    float startZ;
    float distance;
    int   totalScore;

    const string HighScoreKey = "SpindownHighScore";

    void Start()
    {
        startZ        = bike.transform.position.z;
        gameOverPanel?.SetActive(false);
    }

    void Update()
    {
        if (!bike.isAlive) return;

        distance   = Mathf.Abs(bike.transform.position.z - startZ);
        totalScore = Mathf.RoundToInt(distance * 10f) + bike.spinScore;

        if (speedText)    speedText.text    = $"{bike.currentSpeed:0} km/h";
        if (distanceText) distanceText.text = $"{distance:0} m";
        if (spinText)     spinText.text     = bike.spinCount > 0 ? $"x{bike.spinCount} SPIN!" : "";
        if (scoreText)    scoreText.text    = $"{totalScore}";
    }

    public void OnPlayerCrash(int spinBonusAtCrash)
    {
        int final = Mathf.RoundToInt(distance * 10f) + spinBonusAtCrash;

        int best = PlayerPrefs.GetInt(HighScoreKey, 0);
        if (final > best)
        {
            best = final;
            PlayerPrefs.SetInt(HighScoreKey, best);
            PlayerPrefs.Save();
        }

        if (gameOverPanel)   gameOverPanel.SetActive(true);
        if (finalScoreText)  finalScoreText.text  = $"Score: {final}";
        if (highScoreText)   highScoreText.text   = $"Best: {best}";

        // Freeze time slightly for juice
        Time.timeScale = 0.3f;
        Invoke(nameof(UnfreezeTime), 0.5f);
    }

    void UnfreezeTime() => Time.timeScale = 1f;

    public void RestartGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}