using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Inanna.Combat;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// Timed survival raid (P6 lament). Locks its lockables, releases enemy waves and unlocks when time runs out.
    /// Com <see cref="spawnWaves"/>, as ondas surgem dos prefabs atuais com o círculo de invocação, em volta dos
    /// <see cref="spawnPoints"/>. Os inimigos que já estão na arena se voltam contra a Inanna quando o lamento começa.
    /// </summary>
    public class LamentRaid : MonoBehaviour, IActivatable
    {
        [Serializable]
        struct Wave
        {
            [Tooltip("Inactive group of enemies.")]
            public GameObject group;
            [Tooltip("Seconds after the raid starts. Ignored when advanceWhenCleared is on.")]
            [Min(0f)] public float startTime;
        }

        [SerializeField, Min(1f)] float duration = 75f;
        [SerializeField] Wave[] waves = Array.Empty<Wave>();
        [Tooltip("The next wave comes when the current one dies (plus clearedDelay) or after maxWaveInterval, " +
                 "whichever is first. Groups are used as templates and cycle until the raid ends.")]
        [SerializeField] bool advanceWhenCleared;
        [SerializeField, Min(1f)] float maxWaveInterval = 12f;
        [SerializeField, Min(0f)] float clearedDelay = 1.5f;

        [Serializable]
        struct SpawnWave
        {
            [Min(0)] public int errantes;
            [Min(0)] public int guerreiros;
            [Min(0)] public int arqueiros;
            [Min(0)] public int baluartes;
        }

        [Header("Ondas por prefab (no lugar dos grupos)")]
        [SerializeField] SpawnWave[] spawnWaves = Array.Empty<SpawnWave>();
        [SerializeField] GameObject errantePrefab;
        [SerializeField] GameObject guerreiroPrefab;
        [SerializeField] GameObject arqueiroPrefab;
        [SerializeField] GameObject baluartePrefab;
        [Tooltip("Onde as ondas surgem (cada inimigo um pouco espalhado em volta de um ponto).")]
        [SerializeField] Transform[] spawnPoints = Array.Empty<Transform>();
        [SerializeField, Min(0.1f)] float summonDelay = 0.9f;
        [SerializeField] Color summonColor = new(0.65f, 0.4f, 1f, 0.5f);

        [Header("Funeral")]
        [Tooltip("Centro da arena: inimigos vivos dentro do raio se voltam contra a Inanna quando o lamento começa.")]
        [SerializeField] Transform arenaCenter;
        [SerializeField, Min(0f)] float alertRadius = 16f;
        [Tooltip("Ponto do checkpoint gravado quando o lamento começa (vazio = não grava).")]
        [SerializeField] Transform checkpointPoint;
        [SerializeField] string timerLabel = "O LAMENTO";
        [Tooltip("ILockable components (e.g. RoomGate), locked while the raid runs.")]
        [SerializeField] MonoBehaviour[] lockables = Array.Empty<MonoBehaviour>();
        [SerializeField] UnityEvent onStarted = new UnityEvent();
        [SerializeField] UnityEvent onFinished = new UnityEvent();

        Coroutine _routine;
        float _elapsed;
        GUIStyle _timerStyle;

        public bool IsActivated { get; private set; }
        public bool IsFinished { get; private set; }
        public float Duration => duration;

        void Awake()
        {
            foreach (var wave in waves)
                if (wave.group) wave.group.SetActive(false);
        }

        void OnDisable()
        {
            // Never leave the level locked if the raid is interrupted.
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
            Finish(animate: false);
        }

        public void Activate()
        {
            if (IsActivated) return;
            IsActivated = true;
            foreach (var lockable in Lockables) lockable.Lock();
            SaveCheckpoint();
            AlertArena();
            onStarted.Invoke();
            _routine = StartCoroutine(Run());
        }

        void SaveCheckpoint()
        {
            if (!checkpointPoint) return;
            Vector3 point = checkpointPoint.position;
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas)) point = hit.position;
            SaveSystem.SaveCheckpoint(gameObject.scene.name, point + Vector3.up * 0.1f);
        }

        void AlertArena()
        {
            if (!arenaCenter || alertRadius <= 0f) return;
            foreach (var ai in FindObjectsByType<GidimAIBase>(FindObjectsSortMode.None))
            {
                if (ai is NetiBossBase) continue;
                Vector3 offset = ai.transform.position - arenaCenter.position;
                offset.y = 0f;
                if (offset.magnitude <= alertRadius) ai.Alert(alertRadius * 3f);
            }
        }

        IEnumerator Run()
        {
            if (advanceWhenCleared) yield return RunUntilCleared();
            else yield return RunTimed();
            _routine = null;
            Finish(animate: true);
        }

        IEnumerator RunUntilCleared()
        {
            var templates = waves.Where(w => w.group).Select(w => w.group).ToArray();
            float elapsed = 0f;
            _elapsed = 0f;
            int index = 0;
            while (elapsed < duration)
            {
                Health[] current = Array.Empty<Health>();
                if (spawnWaves.Length > 0)
                {
                    var spawned = new List<Health>();
                    float startedAt = Time.time;
                    yield return SpawnRoutine(spawnWaves[index++ % spawnWaves.Length], spawned);
                    elapsed += Time.time - startedAt;
                    _elapsed = elapsed;
                    current = spawned.ToArray();
                }
                else if (templates.Length > 0)
                {
                    var template = templates[index++ % templates.Length];
                    var wave = Instantiate(template, template.transform.parent);
                    wave.name = $"{template.name} (copy {index})";
                    wave.SetActive(true);
                    current = wave.GetComponentsInChildren<Health>();
                }

                float sinceSpawn = 0f, sinceCleared = -1f;
                while (elapsed < duration && sinceSpawn < maxWaveInterval)
                {
                    if (sinceCleared < 0f && current.All(h => !h || h.IsDead)) sinceCleared = 0f;
                    if (sinceCleared >= clearedDelay) break;
                    yield return null;
                    elapsed += Time.deltaTime;
                    _elapsed = elapsed;
                    sinceSpawn += Time.deltaTime;
                    if (sinceCleared >= 0f) sinceCleared += Time.deltaTime;
                }
            }
        }

        IEnumerator RunTimed()
        {
            float elapsed = 0f;
            var pending = waves.OrderBy(w => w.startTime).ToList();
            while (elapsed < duration)
            {
                while (pending.Count > 0 && pending[0].startTime <= elapsed)
                {
                    if (pending[0].group) pending[0].group.SetActive(true);
                    pending.RemoveAt(0);
                }
                elapsed += Time.deltaTime;
                _elapsed = elapsed;
                yield return null;
            }
        }

        IEnumerator SpawnRoutine(SpawnWave wave, List<Health> spawned)
        {
            var prefabs = new List<GameObject>();
            AddPrefabs(prefabs, errantePrefab, wave.errantes);
            AddPrefabs(prefabs, guerreiroPrefab, wave.guerreiros);
            AddPrefabs(prefabs, arqueiroPrefab, wave.arqueiros);
            AddPrefabs(prefabs, baluartePrefab, wave.baluartes);
            if (prefabs.Count == 0) yield break;

            var points = new List<Vector3>();
            int start = UnityEngine.Random.Range(0, Mathf.Max(1, spawnPoints.Length));
            for (int i = 0; i < prefabs.Count; i++) points.Add(SpawnPoint(start + i));

            var circles = new List<(GameObject anchor, AttackTelegraph telegraph)>();
            foreach (Vector3 point in points)
            {
                var anchor = new GameObject("Circulo_Invocacao");
                anchor.transform.position = point;
                var telegraph = new AttackTelegraph(anchor.transform, 0.04f);
                telegraph.ShowSector(360f, 0.9f, summonColor);
                circles.Add((anchor, telegraph));
            }
            for (float t = 0f; t < summonDelay; t += Time.deltaTime)
            {
                foreach (var circle in circles) circle.telegraph.SetProgress(t / summonDelay);
                yield return null;
            }

            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            Transform player = playerObject ? playerObject.transform : null;
            for (int i = 0; i < prefabs.Count; i++)
            {
                Vector3 look = player ? player.position - points[i] : Vector3.forward;
                look.y = 0f;
                GameObject enemy = Instantiate(prefabs[i], points[i], look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
                if (enemy.TryGetComponent(out Health health)) spawned.Add(health);
                if (enemy.TryGetComponent(out GidimAIBase ai)) ai.Alert(alertRadius * 3f);
            }
            foreach (var circle in circles) Destroy(circle.anchor, 0.2f);
        }

        static void AddPrefabs(List<GameObject> list, GameObject prefab, int count)
        {
            if (!prefab) return;
            for (int i = 0; i < count; i++) list.Add(prefab);
        }

        Vector3 SpawnPoint(int index)
        {
            Vector3 basePoint = spawnPoints.Length > 0 && spawnPoints[index % spawnPoints.Length]
                ? spawnPoints[index % spawnPoints.Length].position
                : (arenaCenter ? arenaCenter.position : transform.position);
            Vector2 jitter = UnityEngine.Random.insideUnitCircle * 1.5f;
            Vector3 candidate = basePoint + new Vector3(jitter.x, 0f, jitter.y);
            return NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ? hit.position : basePoint;
        }

        void OnGUI()
        {
            if (!IsActivated || IsFinished || _routine == null) return;
            float remaining = Mathf.Max(0f, duration - _elapsed);
            _timerStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.026f)
            };
            float width = Screen.width * 0.32f;
            var bar = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.075f, width, Screen.height * 0.012f);
            var label = new Rect(0f, bar.y - Screen.height * 0.045f, Screen.width, Screen.height * 0.04f);
            string text = $"{timerLabel}   {Mathf.FloorToInt(remaining / 60f)}:{Mathf.FloorToInt(remaining % 60f):00}";
            _timerStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(label.x + 2f, label.y + 2f, label.width, label.height), text, _timerStyle);
            _timerStyle.normal.textColor = new Color(0.85f, 0.75f, 1f, 1f);
            GUI.Label(label, text, _timerStyle);
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = new Color(0.65f, 0.4f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * remaining / duration, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Finish(bool animate)
        {
            IsFinished = true;
            foreach (var lockable in Lockables)
            {
                if (animate) lockable.Unlock();
                else lockable.SetLockedImmediate(false);
            }
            if (animate) onFinished.Invoke();
        }

        /// <summary>Applies the state instantly, without waves or events (save and route validator). Activated = finished.</summary>
        public void SetActivatedImmediate(bool activated)
        {
            IsActivated = activated;
            IsFinished = activated;
            // Not started: leave the lockables alone. The same door may also belong to a SwitchGate
            // (P6's k' opens with the key; the raid only holds it shut while it runs).
            if (!activated) return;
            foreach (var lockable in Lockables) lockable.SetLockedImmediate(false);
        }

        System.Collections.Generic.IEnumerable<ILockable> Lockables => lockables.Where(l => l).OfType<ILockable>();

        [ContextMenu("Start raid (test)")]
        void ActivateFromContextMenu()
        {
            if (!Application.isPlaying)
            {
                return;
            }
            Activate();
        }

        void OnValidate()
        {
            for (int i = 0; i < lockables.Length; i++)
            {
                if (lockables[i] == null || lockables[i] is ILockable) continue;
                lockables[i] = null;
            }
        }
    }
}
