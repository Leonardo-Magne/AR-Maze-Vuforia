using System;
using UnityEngine;

public class GoalTrigger : MonoBehaviour
{
    public event Action OnBallReachedGoal;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            OnBallReachedGoal?.Invoke();
        }
    }
}