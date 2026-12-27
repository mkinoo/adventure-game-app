using Unity.Scripting.LifecycleManagement;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VerdantRelics
{
    public enum RunState { Ready, Running, Paused, Won, Lost }

    /// <summary>
    /// The single owner of run state. Every other system (HUD, screens, audio, fx) subscribes to its
    /// events instead of reaching into gameplay code. Goal and pressure numbers live here so they can
    /// be tuned live.
    /// </summary>
    [AutoStaticsCleanup] // statics reset on entering Play mode, even without a domain reload
    public partial class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Header("Goal & pressure")]
        public int relicsTarget = 6;
        public int startLives = 3;
        public float runSeconds = 240f;

        [Header("Scoring")]
        public int relicScore = 1000;
        public int stumblePenalty = 100;
        public int timeBonusPerSecond = 20;

        public RunState State { get; private set; } = RunState.Ready;
        public int RelicsCollected { get; private set; }
        public int Lives { get; private set; }
        public float TimeLeft { get; private set; }
        public int Score { get; private set; }
        /// <summary>Unscaled time of the last state change (end screens gate restart on it).</summary>
        public float StateChangedAt { get; private set; }
        public bool CanLeaveEndScreen => (State == RunState.Won || State == RunState.Lost) && Time.unscaledTime - StateChangedAt > 1.2f;

        public event Action<RunState> StateChanged;
        public event Action<int> RelicsChanged;
        public event Action<int> LivesChanged;
        public event Action<int, int> ScoreChanged; // (newScore, delta)
        public event Action LifeLost;
        /// <summary>Raised by Restart so the shell can fade out first; arg = skip the title screen.</summary>
        public event Action<bool> RestartRequested;

        /// <summary>Set just before a reload to jump straight into a run. Consumed (reset) in Start.</summary>
        public static bool SkipTitleOnce;

        void Awake()
        {
            Instance = this;
            ResetRun();
        }

        void Start()
        {
            if (!SkipTitleOnce) return;
            SkipTitleOnce = false;
            StartRun();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void ResetRun()
        {
            RelicsCollected = 0;
            Lives = startLives;
            TimeLeft = runSeconds;
            Score = 0;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (State != RunState.Running) return;
            TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
            if (TimeLeft <= 0f) Lose();
        }

        // ---- Transitions (public so UI, input and verification can drive them) ----
        public void StartRun()
        {
            if (State != RunState.Ready) return;
            Set(RunState.Running);
        }

        public void Pause()
        {
            if (State != RunState.Running) return;
            Time.timeScale = 0f;
            Set(RunState.Paused);
        }

        public void Resume()
        {
            if (State != RunState.Paused) return;
            Time.timeScale = 1f;
            Set(RunState.Running);
        }

        public void TogglePause()
        {
            if (State == RunState.Running) Pause();
            else if (State == RunState.Paused) Resume();
        }

        public void Win()
        {
            if (State != RunState.Running) return;
            AddScore(Mathf.RoundToInt(TimeLeft) * timeBonusPerSecond);
            Set(RunState.Won);
        }

        public void Lose()
        {
            if (State != RunState.Running) return;
            Set(RunState.Lost);
        }

        /// <summary>Request a fresh run (true) or the title screen (false); the shell fades, then calls LoadFresh.</summary>
        public void Restart(bool skipTitle = true)
        {
            if (RestartRequested != null) RestartRequested.Invoke(skipTitle);
            else LoadFresh(skipTitle);
        }

        /// <summary>Fresh run via scene reload. Instance statics are re-assigned in Awake, so nothing leaks.</summary>
        public void LoadFresh(bool skipTitle)
        {
            Time.timeScale = 1f;
            SkipTitleOnce = skipTitle;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ---- Gameplay hooks ----
        public void CollectRelic()
        {
            if (State != RunState.Running) return;
            RelicsCollected++;
            RelicsChanged?.Invoke(RelicsCollected);
            AddScore(relicScore);
            if (RelicsCollected >= relicsTarget) Win();
        }

        public void Stumble()
        {
            if (State != RunState.Running) return;
            AddScore(-Mathf.Min(stumblePenalty, Score));
        }

        /// <summary>Returns true if the player still has lives left (respawn), false if the run ended.</summary>
        public bool LoseLife()
        {
            if (State != RunState.Running) return false;
            Lives = Mathf.Max(0, Lives - 1);
            LivesChanged?.Invoke(Lives);
            LifeLost?.Invoke();
            if (Lives <= 0) { Lose(); return false; }
            return true;
        }

        void AddScore(int delta)
        {
            if (delta == 0) return;
            Score = Mathf.Max(0, Score + delta);
            ScoreChanged?.Invoke(Score, delta);
        }

        void Set(RunState s)
        {
            State = s;
            StateChangedAt = Time.unscaledTime;
            StateChanged?.Invoke(s);
        }
    }
}
