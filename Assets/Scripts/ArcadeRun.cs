using UnityEngine;

public sealed class ArcadeRun
{
    public const int FullCharge = 5;
    public const float PulseRadius = 3.6f;
    private const string BestKey = "SpaceType.Arcade.Best.v1";
    private bool wordHadMistake;

    public int Score { get; private set; }
    public int Best { get; private set; } = PlayerPrefs.GetInt(BestKey, 0);
    public int Streak { get; private set; }
    public int Multiplier => Mathf.Min(4, 1 + Streak / 3);
    public int Charge { get; private set; }
    public int Bosses { get; private set; }
    public bool NewRecord { get; private set; }

    public void Mistake(bool targetLocked)
    {
        Streak = 0;
        wordHadMistake |= targetLocked;
    }

    public void StartWord() => wordHadMistake = false;

    public int CompleteWord(int length, EnemyType type, bool finalWord)
    {
        if (!wordHadMistake) Streak++;
        wordHadMistake = false;
        int bonus = 0;
        if (finalWord)
        {
            switch (type)
            {
                case EnemyType.Meteoroid: bonus = 20; break;
                case EnemyType.Asteroid: bonus = 60; break;
                case EnemyType.Siderit: bonus = 100; break;
                case EnemyType.Planetoid: bonus = 250; Bosses++; break;
            }
        }
        int earned = (length * 10 + bonus) * Multiplier;
        Score += earned;
        Charge = Mathf.Min(FullCharge, Charge + 1);
        return earned;
    }

    public bool UsePulse()
    {
        if (Charge < FullCharge) return false;
        Charge = 0;
        return true;
    }

    public void Finish()
    {
        NewRecord = Score > Best;
        if (!NewRecord) return;
        Best = Score;
        PlayerPrefs.SetInt(BestKey, Best);
        PlayerPrefs.Save();
    }
}
