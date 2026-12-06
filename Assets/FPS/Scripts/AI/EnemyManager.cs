using System.Collections.Generic;
using Unity.FPS.Game;
using UnityEngine;

namespace Unity.FPS.AI
{
    public class EnemyManager : MonoBehaviour
    {
        public List<EnemyController> Enemies { get; private set; }
        public int NumberOfEnemiesTotal { get; private set; }
        public int NumberOfEnemiesRemaining => Enemies.Count + m_OtherEnemies.Count;

        // Enemigos que no usan EnemyController (por ejemplo el Flood), pero cuentan para el objetivo
        readonly List<GameObject> m_OtherEnemies = new List<GameObject>();

        void Awake()
        {
            Enemies = new List<EnemyController>();
        }

        public void RegisterOtherEnemy(GameObject enemy)
        {
            if (m_OtherEnemies.Contains(enemy)) return;
            m_OtherEnemies.Add(enemy);
            NumberOfEnemiesTotal++;
        }

        public void UnregisterOtherEnemy(GameObject enemyKilled)
        {
            if (!m_OtherEnemies.Contains(enemyKilled)) return;

            EnemyKillEvent evt = Events.EnemyKillEvent;
            evt.Enemy = enemyKilled;
            evt.RemainingEnemyCount = NumberOfEnemiesRemaining - 1;
            EventManager.Broadcast(evt);

            m_OtherEnemies.Remove(enemyKilled);
        }

        public void RegisterEnemy(EnemyController enemy)
        {
            Enemies.Add(enemy);

            NumberOfEnemiesTotal++;
        }

        public void UnregisterEnemy(EnemyController enemyKilled)
        {
            int enemiesRemainingNotification = NumberOfEnemiesRemaining - 1;

            EnemyKillEvent evt = Events.EnemyKillEvent;
            evt.Enemy = enemyKilled.gameObject;
            evt.RemainingEnemyCount = enemiesRemainingNotification;
            EventManager.Broadcast(evt);

            // removes the enemy from the list, so that we can keep track of how many are left on the map
            Enemies.Remove(enemyKilled);
        }
    }
}