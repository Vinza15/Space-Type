using System;
using System.Collections.Generic;
using UnityEngine;

public class TypingManager : MonoBehaviour
{
    [Header("Referensi")]
    [SerializeField] private EnemySpawner enemySpawner;
    [SerializeField] private Tower tower;

    private Enemy lockedEnemy;
    private int correctKeystrokes;
    private int wrongKeystrokes;

    public int CorrectKeystrokes => correctKeystrokes;
    public int WrongKeystrokes => wrongKeystrokes;
    public int TotalKeystrokes => correctKeystrokes + wrongKeystrokes;
    public float AccuracyPercent
    {
        get
        {
            int total = TotalKeystrokes;
            return total > 0 ? (correctKeystrokes * 100f) / total : 100f;
        }
    }

    public event Action OnCorrectKey;
    public event Action OnWrongKey;
    public static event Action<Enemy, Vector3> OnWordCompleted;

    public void ResetStats()
    {
        correctKeystrokes = 0;
        wrongKeystrokes = 0;
        ReleaseLock();
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.IsPlaying)
        {
            return;
        }

        if (tower != null && tower.IsDestroyed)
        {
            ReleaseLock();
            return;
        }

        // Bersihkan kunci jika musuh sudah hancur (misalnya menabrak tower)
        if (lockedEnemy != null && !lockedEnemy.IsAlive)
        {
            lockedEnemy = null;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ReleaseLock();
        }

        string typedInput = Input.inputString;
        if (string.IsNullOrEmpty(typedInput))
        {
            return;
        }

        for (int i = 0; i < typedInput.Length; i++)
        {
            ProcessCharacter(typedInput[i]);
        }
    }

    private void ProcessCharacter(char rawChar)
    {
        if (rawChar == '\b')
        {
            ReleaseLock();
            return;
        }

        char c = char.ToLowerInvariant(rawChar);
        GameManager game = GameManager.Instance;
        if (c == ' ' && game != null && game.IsArcade) return;
        if (!char.IsLetter(c) && c != ' ')
        {
            return;
        }

        if (lockedEnemy == null)
        {
            if (c == ' ')
            {
                return;
            }

            TryLockNearestEnemy(c);
            return;
        }

        ProcessCharOnLockedEnemy(c);
    }

    private void TryLockNearestEnemy(char firstChar)
    {
        if (enemySpawner == null)
        {
            return;
        }

        IReadOnlyList<Enemy> enemies = enemySpawner.ActiveEnemies;
        Vector3 center = tower != null ? tower.transform.position : Vector3.zero;

        Enemy nearest = null;
        float nearestSqrDist = float.MaxValue;

        for (int i = 0; i < enemies.Count; i++)
        {
            Enemy candidate = enemies[i];
            if (candidate == null || !candidate.IsAlive)
            {
                continue;
            }

            string word = candidate.CurrentWord;
            if (string.IsNullOrEmpty(word) || word[0] != firstChar)
            {
                continue;
            }

            float sqrDist = (candidate.transform.position - center).sqrMagnitude;
            if (sqrDist < nearestSqrDist)
            {
                nearestSqrDist = sqrDist;
                nearest = candidate;
            }
        }

        if (nearest != null)
        {
            GameManager.Instance?.BeginArcadeWord();
            lockedEnemy = nearest;
            lockedEnemy.SetLocked(true);
            ProcessCharOnLockedEnemy(firstChar);
        }
        else if (enemies.Count > 0)
        {
            GameManager.Instance?.ArcadeMistake(false);
        }
    }

    private void ProcessCharOnLockedEnemy(char c)
    {
        if (lockedEnemy == null || !lockedEnemy.IsAlive)
        {
            lockedEnemy = null;
            return;
        }

        if (c == lockedEnemy.CurrentExpectedChar)
        {
            correctKeystrokes++;
            OnCorrectKey?.Invoke();
            lockedEnemy.AdvanceTypedChar();

            if (lockedEnemy.IsCurrentWordCompleted)
            {
                Enemy completedEnemy = lockedEnemy;
                Vector3 completedPos = completedEnemy.transform.position;
                GameManager.Instance?.ScoreArcadeWord(completedEnemy);

                if (lockedEnemy.HasNextWord)
                {
                    lockedEnemy.MoveToNextWord();
                    // Lepas kunci otomatis setelah satu kata selesai agar pemain bebas memprioritaskan musuh lain
                    lockedEnemy.SetLocked(false);
                    lockedEnemy = null;
                }
                else
                {
                    lockedEnemy.KillByPlayer();
                    lockedEnemy = null;
                }

                // Kirim posisi saat event terjadi agar efek visual tetap valid meski musuh hancur di frame yang sama
                OnWordCompleted?.Invoke(completedEnemy, completedPos);
            }
        }
        else
        {
            // Huruf salah diabaikan tanpa melepas kunci atau mereset progres, hanya kedip merah dan dicatat ke akurasi
            wrongKeystrokes++;
            GameManager.Instance?.ArcadeMistake(true);
            OnWrongKey?.Invoke();
            lockedEnemy.TriggerErrorFlash();
        }
    }

    private void ReleaseLock()
    {
        if (lockedEnemy != null)
        {
            if (lockedEnemy.IsAlive)
            {
                lockedEnemy.SetLocked(false);
                lockedEnemy.ResetTypedProgress();
            }

            lockedEnemy = null;
        }
    }
}
