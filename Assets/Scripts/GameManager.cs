using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public enum HunterGameState { MainMenu, Playing, Victory, GameOver }

public sealed class GameManager : MonoBehaviour
{
    [Header("Game rules")]
    [SerializeField] private int startingHealth = 3;
    [SerializeField] private bool winImmediatelyWhenAllGuardsAreDefeated;

    [Header("HUD")]
    [SerializeField] private TMP_Text enemyCountText;
    [SerializeField] private TMP_Text gemCountText;
    [SerializeField] private TMP_Text healthText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private TMP_Text victoryMessageText;
    [SerializeField] private TMP_Text gameOverMessageText;
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private GameObject extractionVisual;

    private readonly HashSet<EnemyGuard> _activeGuards = new HashSet<EnemyGuard>();
    private int _remainingGuards;
    private int _health;
    private int _gems;
    private int _score;
    private HunterGameState _state = HunterGameState.MainMenu;
    private bool _extractionUnlocked;

    public bool IsPlaying => _state == HunterGameState.Playing;
    public int RemainingGuards => _remainingGuards;
    public int Health => _health;
    public int Gems => _gems;
    public int Score => _score;
    public bool ExtractionUnlocked => _extractionUnlocked;
    public HunterGameState State => _state;

    private void Awake()
    {
        Time.timeScale = 0f;
        _health = startingHealth;
        _state = HunterGameState.MainMenu;
        SetPanel(mainMenuPanel, true);
        SetPanel(victoryPanel, false);
        SetPanel(gameOverPanel, false);
        if (extractionVisual != null) extractionVisual.SetActive(false);
        RefreshHud();
    }

    public void StartGame()
    {
        if (_state != HunterGameState.MainMenu) return;
        _state = HunterGameState.Playing;
        Time.timeScale = 1f;
        SetPanel(mainMenuPanel, false);
        RefreshHud();
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        string sceneName = SceneManager.GetActiveScene().name;
        SceneManager.LoadScene(sceneName);
    }

    public void RegisterGuard(EnemyGuard guard)
    {
        if (guard == null || !_activeGuards.Add(guard)) return;
        _remainingGuards++;
        RefreshHud();
    }

    public void UnregisterGuard(EnemyGuard guard)
    {
        if (guard == null || !_activeGuards.Remove(guard)) return;
        if (guard.State != GuardState.Dead)
        {
            _remainingGuards = Mathf.Max(0, _remainingGuards - 1);
            RefreshHud();
            CheckExtractionUnlock();
        }
    }

    public void GuardEliminated(EnemyGuard guard)
    {
        if (guard == null || !_activeGuards.Remove(guard)) return;
        _remainingGuards = Mathf.Max(0, _remainingGuards - 1);
        _score += 100;
        RefreshHud();
        CheckExtractionUnlock();
    }

    public void CollectGem(int value)
    {
        if (!IsPlaying) return;
        _gems += Mathf.Max(1, value);
        _score += Mathf.Max(1, value) * 25;
        RefreshHud();
    }

    public void DamagePlayer(int amount)
    {
        if (!IsPlaying || amount <= 0) return;
        _health = Mathf.Max(0, _health - amount);
        RefreshHud();
        if (_health <= 0) SetGameOver();
    }

    public void TryExtract()
    {
        if (IsPlaying && _extractionUnlocked) SetVictory();
    }

    private void CheckExtractionUnlock()
    {
        if (_remainingGuards > 0 || _extractionUnlocked) return;
        _extractionUnlocked = true;
        if (extractionVisual != null)
        {
            extractionVisual.SetActive(true);
            ExtractionZone zone = extractionVisual.GetComponent<ExtractionZone>();
            if (zone != null) zone.SetUnlocked();
        }
        RefreshHud();
        if (winImmediatelyWhenAllGuardsAreDefeated) SetVictory();
    }

    private void SetVictory()
    {
        if (_state != HunterGameState.Playing) return;
        _state = HunterGameState.Victory;
        Time.timeScale = 0f;
        SetPanel(victoryPanel, true);
        SetPanel(gameOverPanel, false);
        if (victoryMessageText != null) victoryMessageText.text = "MISSION COMPLETE  |  SCORE " + _score;
        RefreshHud();
    }

    private void SetGameOver()
    {
        if (_state != HunterGameState.Playing) return;
        _state = HunterGameState.GameOver;
        Time.timeScale = 0f;
        SetPanel(gameOverPanel, true);
        SetPanel(victoryPanel, false);
        if (gameOverMessageText != null) gameOverMessageText.text = "ASSASSIN DOWN  |  SCORE " + _score;
        RefreshHud();
    }

    private void RefreshHud()
    {
        if (enemyCountText != null) enemyCountText.text = "GUARDS  " + _remainingGuards.ToString("00");
        if (gemCountText != null) gemCountText.text = "GEMS  " + _gems.ToString("00");
        if (healthText != null) healthText.text = "VITALS  " + _health + " / " + startingHealth;
        if (scoreText != null) scoreText.text = "SCORE  " + _score.ToString("00000");
        if (objectiveText != null)
        {
            objectiveText.text = _extractionUnlocked ? "OBJECTIVE  EXTRACT AT GREEN ZONE" : "OBJECTIVE  ELIMINATE ALL GUARDS";
        }
    }

    private static void SetPanel(GameObject panel, bool active)
    {
        if (panel != null) panel.SetActive(active);
    }

}
