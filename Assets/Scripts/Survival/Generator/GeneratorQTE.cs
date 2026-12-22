
using UnityEngine;
using System.Collections.Generic;

[DisallowMultipleComponent]
public class GeneratorQTE : MonoBehaviour
{
    public enum QTEType
    {
        Timing,
        Reaction,
        Sequence,
        Memory,
        VoltageControl,
        CircuitMatching
    }

    public enum Difficulty
    {
        Easy,
        Medium,
        Hard
    }

    [System.Serializable]
    public class Challenge
    {
        public QTEType type;
        public Difficulty difficulty;
    }

    [SerializeField] private List<Challenge> assignedChallenges = new();

    public void GenerateChallenges(int count)
    {
        assignedChallenges.Clear();

        List<QTEType> availableTypes = new()
        {
            QTEType.Timing,
            QTEType.Reaction,
            QTEType.Sequence,
            QTEType.Memory,
            QTEType.VoltageControl,
            QTEType.CircuitMatching
        };

        count = Mathf.Clamp(count, 1, availableTypes.Count);

        for (int i = 0; i < count; i++)
        {
            int index = Random.Range(0, availableTypes.Count);

            Challenge challenge = new Challenge
            {
                type = availableTypes[index],
                difficulty = (Difficulty)Random.Range(0, 3)
            };

            assignedChallenges.Add(challenge);
            availableTypes.RemoveAt(index);
        }
    }

    public Challenge GetChallenge(int index)
    {
        return assignedChallenges[index];
    }
}
