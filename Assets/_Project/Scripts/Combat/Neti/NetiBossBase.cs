using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Inanna.UI;
using Random = UnityEngine.Random;

namespace Inanna.Combat
{
    /// <summary>
    /// Base dos encontros com Neti: ativação por proximidade, barra de chefe, fases por vida, invocações,
    /// perseguição sem desistir (vai até a última posição vista quando Inanna some), movimentação entre os
    /// golpes (circula e mantém distância) e os golpes compartilhados pelas três versões.
    /// </summary>
    public abstract class NetiBossBase : GidimAIBase
    {
        /// <summary>Leva de inimigos invocada quando a vida chega a <see cref="atHealth"/>.</summary>
        [Serializable]
        public struct SummonWave
        {
            [Range(0f, 1f)] public float atHealth;
            public int errantes;
            public int guerreiros;
            public int arqueiros;
            public int baluartes;
            [Tooltip("Neti fica invulnerável enquanto a leva estiver viva.")]
            public bool shield;

            public SummonWave(float atHealth, int errantes, int guerreiros, int arqueiros, int baluartes, bool shield)
            {
                this.atHealth = atHealth;
                this.errantes = errantes;
                this.guerreiros = guerreiros;
                this.arqueiros = arqueiros;
                this.baluartes = baluartes;
                this.shield = shield;
            }

            public int Total => errantes + guerreiros + arqueiros + baluartes;
        }

        [Header("Neti")]
        [SerializeField] string bossName = "Neti";
        [SerializeField] string bossTitle = "Guardião dos Portões do Arali";
        [SerializeField] protected float moveSpeed = 3.6f;
        [SerializeField] float activationRange = 9f;
        [Tooltip("Multiplica a duração dos atordoamentos recebidos.")]
        [Range(0f, 1f)] [SerializeField] float stunResistance = 0.5f;
        [Tooltip("Grava um checkpoint quando a luta começa, no último ponto em que a Inanna esteve antes de chegar na arena.")]
        [SerializeField] bool saveCheckpointOnActivate = true;
        [Tooltip("O checkpoint fica onde a Inanna esteve pela última vez a esta distância além do alcance de ativação.")]
        [SerializeField, Min(0f)] float checkpointBackoff = 5f;

        [Header("Falas")]
        [Tooltip("Conversa antes da luta. Só aparece na primeira tentativa (voltar do checkpoint pula).")]
        [SerializeField] DialogueLine[] introLines = Array.Empty<DialogueLine>();
        [Tooltip("Conversa depois que o Neti é derrotado.")]
        [SerializeField] DialogueLine[] defeatLines = Array.Empty<DialogueLine>();
        [SerializeField] float defeatDialogueDelay = 1.2f;

        static readonly HashSet<string> IntroSeen = new();
        bool _talking;
        [Tooltip("Frações de vida que iniciam cada nova fase, em ordem decrescente.")]
        [SerializeField] float[] phaseThresholds = { 0.5f };

        [Header("Transição de fase")]
        [SerializeField] float roarRadius = 3.4f;
        [SerializeField] float roarTelegraph = 0.8f;
        [SerializeField] float roarDamage = 10f;
        [SerializeField] float roarKnockback = 8f;

        [Header("Invocação")]
        [SerializeField] GameObject errantePrefab;
        [SerializeField] GameObject guerreiroPrefab;
        [SerializeField] GameObject arqueiroPrefab;
        [SerializeField] GameObject baluartePrefab;
        [SerializeField] SummonWave[] summonWaves = Array.Empty<SummonWave>();
        [SerializeField] float summonDelay = 0.9f;
        [SerializeField] string shieldHint = "Neti está protegido enquanto os invocados viverem.";
        [SerializeField] string shieldDownHint = "O escudo de Neti caiu!";

        [Header("Abertura")]
        [Tooltip("Depois de quantos ataques o Neti para e fica exposto. 0 desliga.")]
        [SerializeField, Min(0)] int attacksBeforeOpening;
        [SerializeField, Min(0.5f)] float openingDuration = 3f;
        [SerializeField] string openingHint = "Neti está exposto. Ataque!";

        [Header("Cores do Neti")]
        [SerializeField] protected Color spectralColor = new(0.65f, 0.4f, 1f, 1f);
        [SerializeField] protected Color guardColor = new(0.3f, 0.6f, 1f, 0.5f);

        protected bool Activated { get; private set; }
        protected int Phase { get; private set; } = 1;
        protected BossHealthBar Bar { get; private set; }
        protected float HealthFraction => health && health.Max > 0f ? health.Current / health.Max : 1f;
        protected Vector3 LastKnownPlayerPosition { get; private set; }
        protected bool Shielded { get; private set; }
        protected int LivingSummons
        {
            get
            {
                _summons.RemoveAll(s => !s || s.IsDead);
                return _summons.Count;
            }
        }
        protected bool HitLanded;

        readonly List<Health> _summons = new();
        int _lastChoice = -1;
        int _nextWave;
        bool _waveSpawned = true;
        float _footOffset;
        float _hintUntil;
        Renderer[] _renderers;
        GameObject _shieldVisual;

        protected virtual void Awake()
        {
            InitializeBase(moveSpeed, 0.2f);
            Collider body = GetComponent<Collider>();
            _footOffset = body ? body.bounds.min.y - transform.position.y : 0f;
            _renderers = Array.FindAll(GetComponentsInChildren<Renderer>(), r => r.enabled);
        }

        protected virtual void Update()
        {
            if (Shielded && !Busy && LivingSummons == 0) DropShield();
            if (_hintUntil > 0f && Time.time >= _hintUntil)
            {
                _hintUntil = 0f;
                if (Bar && !Shielded) Bar.SetHint(null);
            }
            if (!BossTick()) return;
            if (Busy) return;
            if (TrySummon()) return;
            if (TryOpening()) return;
            Think();
        }

        int _attacksSinceOpening;

        /// <summary>Como RunAction, mas conta para a abertura (o Neti para depois de N ataques).</summary>
        protected void RunAttack(IEnumerator routine)
        {
            _attacksSinceOpening++;
            RunAction(routine);
        }

        bool TryOpening()
        {
            if (attacksBeforeOpening <= 0 || Shielded || _attacksSinceOpening < attacksBeforeOpening) return false;
            _attacksSinceOpening = 0;
            RunAction(Opening());
            return true;
        }

        IEnumerator Opening()
        {
            StopAgent();
            ShowHint(openingHint, openingDuration);
            yield return new WaitForSeconds(openingDuration);
        }

        /// <summary>Decide a próxima ação. Só é chamado quando o Neti está livre.</summary>
        protected abstract void Think();

        protected virtual void OnActivated() { }
        protected virtual IEnumerator OnPhaseChanged(int phase) => Roar();
        protected virtual void WhilePlayerHidden() => SetDestination(LastKnownPlayerPosition);

        bool BossTick()
        {
            if (Dead) return false;
            if (!player && !FindPlayer()) return false;
            if (!EnsureAgentOnNavMesh()) return false;

            if (!Activated)
            {
                if (PlayerAlive && PlayerDistance > activationRange + checkpointBackoff)
                {
                    _approachPoint = player.position;
                    _hasApproachPoint = true;
                }
                if (!PlayerAlive || PlayerHidden || !IsSameFloor() || PlayerDistance > activationRange || !HasLineOfSight()) return false;
                Activate();
            }

            if (_talking) return false;
            if (Time.time < StunUntil)
            {
                CancelAction();
                StopAgent();
                return false;
            }
            if (!PlayerAlive)
            {
                CancelAction();
                StopAgent();
                return false;
            }
            if (PlayerHidden)
            {
                if (Busy) CancelAction();
                WhilePlayerHidden();
                return false;
            }
            LastKnownPlayerPosition = player.position;

            int phase = 1;
            foreach (float threshold in phaseThresholds)
                if (HealthFraction <= threshold) phase++;
            if (phase > Phase)
            {
                Phase = phase;
                RunAction(OnPhaseChanged(phase));
                return false;
            }

            return !IsHitStunned;
        }

        Vector3 _approachPoint;
        bool _hasApproachPoint;

        void Activate()
        {
            Activated = true;
            detectionRange = Mathf.Max(detectionRange, 60f);
            loseInterestRange = Mathf.Max(loseInterestRange, 60f);
            LastKnownPlayerPosition = player.position;
            string key = gameObject.scene.name + "/" + name;
            if (introLines != null && introLines.Length > 0 && IntroSeen.Add(key))
            {
                _talking = true;
                StopAgent();
                FacePlayer(9999f);
                DialogueBox.Show(introLines, null, _ =>
                {
                    _talking = false;
                    BeginFight();
                });
                return;
            }
            BeginFight();
        }

        void BeginFight()
        {
            Bar = BossHealthBar.Create(health, bossName, bossTitle);
            if (saveCheckpointOnActivate && PlayerAlive)
                SaveSystem.SaveCheckpoint(gameObject.scene.name, (_hasApproachPoint ? _approachPoint : player.position) + Vector3.up * 0.1f);
            OnActivated();
        }

        public override void Stun(float duration) => base.Stun(duration * stunResistance);

        protected override void OnDeath()
        {
            if (Bar) Bar.FadeOutAndDestroy(1.5f);
            if (_shieldVisual) Destroy(_shieldVisual);
            // Os invocados se desfazem junto com o Neti.
            foreach (Health summon in _summons)
                if (summon && !summon.IsDead)
                    summon.TakeDamage(new DamageInfo(99999f, transform.position, Vector3.up, 0f, gameObject));
            _summons.Clear();
            foreach (Renderer r in _renderers)
                if (r) r.enabled = true;
            StartCoroutine(DefeatedPose());
        }

        /// <summary>O Neti é derrotado, não morto: cai de joelhos e fica na arena (provisório até o modelo).</summary>
        IEnumerator DefeatedPose()
        {
            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            Vector3 endPosition = startPosition + Vector3.up * (_footOffset * 0.35f);
            Quaternion endRotation = Quaternion.AngleAxis(28f, Vector3.Cross(Vector3.up, forward)) * startRotation;
            const float duration = 0.9f;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                transform.SetPositionAndRotation(Vector3.Lerp(startPosition, endPosition, eased),
                    Quaternion.Slerp(startRotation, endRotation, eased));
                yield return null;
            }
            transform.SetPositionAndRotation(endPosition, endRotation);

            if (defeatLines == null || defeatLines.Length == 0) yield break;
            yield return new WaitForSeconds(defeatDialogueDelay);
            if (PlayerAlive) DialogueBox.Show(defeatLines, null, null);
        }

        protected override void OnDestroy()
        {
            if (Bar) Destroy(Bar.gameObject);
            base.OnDestroy();
        }

        protected void ShowHint(string text, float duration)
        {
            if (!Bar) return;
            Bar.SetHint(text);
            _hintUntil = duration > 0f ? Time.time + duration : 0f;
        }

        // ---------------- Escolha ----------------

        /// <summary>Sorteio ponderado que reduz a chance de repetir a última escolha. Retorna -1 se nada estiver disponível.</summary>
        protected int ChooseWeighted(params float[] weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                if (i == _lastChoice) weights[i] *= 0.3f;
                total += Mathf.Max(0f, weights[i]);
            }
            if (total <= 0f) return -1;
            float roll = Random.value * total;
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= Mathf.Max(0f, weights[i]);
                if (roll <= 0f && weights[i] > 0f) return _lastChoice = i;
            }
            return _lastChoice = weights.Length - 1;
        }

        protected bool PlayerBehind()
        {
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            return to.sqrMagnitude > 0.001f && Vector3.Dot(transform.forward, to.normalized) < -0.2f;
        }

        // ---------------- Movimento ----------------

        /// <summary>
        /// Circula a Inanna mantendo a distância preferida por <paramref name="duration"/> segundos.
        /// Troca de lado quando bate em parede.
        /// </summary>
        protected IEnumerator Reposition(float duration, float preferredDistance, float tolerance = 1f)
        {
            float end = Time.time + duration;
            int side = Random.value < 0.5f ? 1 : -1;
            float nextPick = 0f;
            while (Time.time < end)
            {
                FacePlayer(540f);
                if (Time.time >= nextPick)
                {
                    nextPick = Time.time + 0.2f;
                    Vector3 from = transform.position - player.position;
                    from.y = 0f;
                    if (from.sqrMagnitude < 0.01f) from = -transform.forward;
                    float distance = Mathf.Clamp(from.magnitude, preferredDistance - tolerance, preferredDistance + tolerance);
                    Vector3 direction = Quaternion.Euler(0f, 40f * side, 0f) * from.normalized;
                    if (!SetDestination(player.position + direction * distance, 2f))
                    {
                        side = -side;
                        SetDestination(player.position + Quaternion.Euler(0f, 40f * side, 0f) * from.normalized * distance, 2f);
                    }
                }
                yield return null;
            }
            StopAgent(false);
        }

        protected IEnumerator Backstep(float distance) => Hop(-DirectionToPlayer(), distance, 0.2f);

        /// <summary>Some e reaparece em <paramref name="destination"/>, avisando o ponto de chegada no chão.</summary>
        protected IEnumerator Blink(Vector3 destination, float warning = 0.4f)
        {
            if (!agent || !NavMesh.SamplePosition(destination, out NavMeshHit hit, 2.5f, agent.areaMask)) yield break;
            if (Mathf.Abs(hit.position.y - FootPosition.y) > floorHeightTolerance) yield break;
            StopAgent();
            SpawnBurst(transform.position, 1f, 0.01f, 0f, 0f);
            SpawnBurst(hit.position, 1f, warning, 0f, 0f);
            SetVisible(false);
            yield return new WaitForSeconds(warning);
            agent.Warp(hit.position);
            SetVisible(true);
            FacePlayer(10000f);
        }

        protected Vector3 PointBehindPlayer(float distance)
        {
            Vector3 back = player.position - transform.position;
            back.y = 0f;
            back = back.sqrMagnitude > 0.01f ? back.normalized : Vector3.forward;
            return player.position + back * distance;
        }

        void SetVisible(bool visible)
        {
            foreach (Renderer r in _renderers)
                if (r) r.enabled = visible;
        }

        // ---------------- Invocação ----------------

        bool TrySummon()
        {
            if (Shielded || _nextWave >= summonWaves.Length) return false;
            SummonWave wave = summonWaves[_nextWave];
            if (HealthFraction > wave.atHealth || wave.Total == 0) return false;
            _nextWave++;
            RunAction(SummonRoutine(wave));
            return true;
        }

        IEnumerator SummonRoutine(SummonWave wave)
        {
            StopAgent();
            _waveSpawned = false;
            if (wave.shield) RaiseShield();

            var spawns = new List<(GameObject prefab, Vector3 point)>();
            AddSpawns(spawns, errantePrefab, wave.errantes, transform.position, 3.2f);
            AddSpawns(spawns, guerreiroPrefab, wave.guerreiros, transform.position, 3.6f);
            AddSpawns(spawns, baluartePrefab, wave.baluartes, transform.position, 4f);
            AddSpawns(spawns, arqueiroPrefab, wave.arqueiros, player.position, 7f);
            foreach (var spawn in spawns) SpawnBurst(spawn.point, 0.8f, summonDelay, 0f, 0f);

            float end = Time.time + summonDelay;
            while (Time.time < end)
            {
                FacePlayer(360f);
                yield return null;
            }

            foreach (var spawn in spawns)
            {
                Vector3 look = player.position - spawn.point;
                look.y = 0f;
                GameObject summon = Instantiate(spawn.prefab, spawn.point, look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity);
                if (summon.TryGetComponent(out Health summonHealth)) _summons.Add(summonHealth);
            }
            _waveSpawned = true;
            if (wave.shield) ShowHint(shieldHint, 0f);
            OnWaveSummoned(wave);
            yield return new WaitForSeconds(0.3f);
        }

        protected virtual void OnWaveSummoned(SummonWave wave) { }

        void AddSpawns(List<(GameObject, Vector3)> spawns, GameObject prefab, int count, Vector3 center, float radius)
        {
            if (!prefab || count <= 0) return;
            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, offset + i * 360f / count, 0f) * Vector3.forward;
                Vector3 point = transform.position + DirectionToPlayer() * 1.5f;
                for (float r = radius; r >= 1.2f; r -= 0.8f)
                {
                    Vector3 candidate = center + direction * r;
                    if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) &&
                        Mathf.Abs(hit.position.y - FootPosition.y) <= floorHeightTolerance)
                    {
                        point = hit.position;
                        break;
                    }
                }
                spawns.Add((prefab, point));
            }
        }

        void RaiseShield()
        {
            Shielded = true;
            if (health) health.Invulnerable = true;
            if (!_shieldVisual) _shieldVisual = CreateShieldVisual();
            _shieldVisual.SetActive(true);
        }

        void DropShield()
        {
            Shielded = false;
            if (health) health.Invulnerable = false;
            if (_shieldVisual) _shieldVisual.SetActive(false);
            ShowHint(shieldDownHint, 2.5f);
        }

        protected override void OnActionFinished()
        {
            if (_waveSpawned) return;
            // Invocação interrompida antes de criar os inimigos: a leva é refeita depois.
            _waveSpawned = true;
            _nextWave--;
            if (Shielded)
            {
                Shielded = false;
                if (health) health.Invulnerable = false;
                if (_shieldVisual) _shieldVisual.SetActive(false);
            }
        }

        GameObject CreateShieldVisual()
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "EscudoEspectral";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            Collider body = GetComponent<Collider>();
            Vector3 size = body ? body.bounds.size : new Vector3(1f, 2f, 1f);
            sphere.transform.position = body ? body.bounds.center : transform.position + Vector3.up;
            float diameter = Mathf.Max(size.x, size.y, size.z) * 1.15f;
            Vector3 parentScale = transform.lossyScale;
            sphere.transform.localScale = new Vector3(diameter / parentScale.x, diameter / parentScale.y, diameter / parentScale.z);
            Renderer r = sphere.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Runtime_NetiShield" };
            Color color = guardColor;
            color.a = 0.25f;
            r.sharedMaterial.color = color;
            return sphere;
        }

        // ---------------- Golpes compartilhados ----------------

        protected IEnumerator SectorStrike(float angle, float range, float telegraph, float damage, float knockback, float tracking = 0.6f, float step = 0f)
        {
            StopAgent();
            AttackTelegraph t = Telegraph;
            t?.ShowSector(angle, range, telegraphColor);
            yield return Windup(telegraph, tracking, p => t?.SetProgress(p));
            if (ActionInterrupted) yield break;
            t?.SetColor(activeAttackColor);
            if (step > 0f) yield return Dash(transform.forward, step, 0.08f);
            if (PlayerInSector(range, angle * 0.5f)) DamagePlayer(damage, knockback);
            yield return new WaitForSeconds(0.12f);
            t?.Hide();
        }

        protected IEnumerator LungeStrike(float length, float width, float lunge, float lungeDuration, float telegraph, float damage, float knockback, float tracking = 0.7f)
        {
            StopAgent();
            AttackTelegraph t = Telegraph;
            t?.ShowRect(length + lunge, width, telegraphColor);
            yield return Windup(telegraph, tracking, p => t?.SetProgress(p));
            if (ActionInterrupted) yield break;
            t?.SetColor(activeAttackColor);
            HitLanded = false;
            void TryHit()
            {
                if (HitLanded || !PlayerInRect(length, width * 0.5f)) return;
                HitLanded = true;
                DamagePlayer(damage, knockback, transform.forward);
            }
            yield return Dash(transform.forward, lunge, lungeDuration, TryHit);
            TryHit();
            yield return new WaitForSeconds(0.12f);
            t?.Hide();
        }

        protected IEnumerator Spin(float range, float telegraph, float damage, float knockback)
        {
            StopAgent();
            AttackTelegraph t = Telegraph;
            t?.ShowSector(360f, range, telegraphColor);
            yield return Windup(telegraph, 0f, p => t?.SetProgress(p));
            if (ActionInterrupted) yield break;
            t?.SetColor(activeAttackColor);
            if (PlayerDistance <= range + PlayerRadius && IsSameFloor()) DamagePlayer(damage, knockback);
            yield return new WaitForSeconds(0.15f);
            t?.Hide();
        }

        protected IEnumerator Roar()
        {
            StopAgent();
            AttackTelegraph t = Telegraph;
            Color warning = spectralColor;
            warning.a = 0.5f;
            t?.ShowSector(360f, roarRadius, warning);
            float start = Time.time;
            while (Time.time - start < roarTelegraph)
            {
                t?.SetProgress((Time.time - start) / roarTelegraph);
                yield return null;
            }
            t?.SetColor(activeAttackColor);
            if (PlayerDistance <= roarRadius + PlayerRadius && IsSameFloor()) DamagePlayer(roarDamage, roarKnockback);
            yield return new WaitForSeconds(0.2f);
            t?.Hide();
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Lança projéteis espectrais em leque na direção da Inanna.</summary>
        protected void FireFan(int count, float spread, float speed, float damage, float maxDistance = 16f, float angleOffset = 0f)
        {
            Vector3 forward = Quaternion.Euler(0f, angleOffset, 0f) * DirectionToPlayer();
            Vector3 origin = transform.position + Vector3.up * 0.2f + forward * 0.6f;
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(-spread * 0.5f, spread * 0.5f, i / (float)(count - 1)) : 0f;
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * forward;
                GidimArrowProjectile.Spawn(origin, direction, speed, damage, maxDistance, 0.25f, spectralColor);
            }
        }

        protected IEnumerator SpearFan(int count, float spread, float telegraph, float speed, float damage, int volleys = 1, float volleyGap = 0.35f)
        {
            StopAgent();
            for (int v = 0; v < volleys; v++)
            {
                AttackTelegraph t = Telegraph;
                t?.ShowSector(spread + 6f, 6f, telegraphColor);
                yield return Windup(telegraph, 0.85f, p => t?.SetProgress(p));
                if (ActionInterrupted) yield break;
                t?.Hide();
                FireFan(count, spread, speed, damage, 16f, v % 2 == 1 ? spread / (count * 2f) : 0f);
                if (v < volleys - 1) yield return new WaitForSeconds(volleyGap);
            }
        }

        /// <summary>Explosões em sequência sobre a Inanna; as ímpares tentam prever o movimento dela.</summary>
        protected IEnumerator SpearRain(int count, float radius, float delay, float interval, float damage, float knockback)
        {
            StopAgent();
            Vector3 previous = player.position;
            for (int i = 0; i < count; i++)
            {
                FacePlayer(10000f);
                Vector3 velocity = (player.position - previous) / Mathf.Max(0.01f, interval);
                velocity.y = 0f;
                Vector3 target = player.position + (i % 2 == 1 ? Vector3.ClampMagnitude(velocity * 0.5f, 2f) : Vector3.zero);
                previous = player.position;
                SpawnBurst(target, radius, delay, damage, knockback);
                yield return new WaitForSeconds(interval);
            }
        }

        /// <summary>Linha de explosões que avança do Neti em direção à Inanna.</summary>
        protected void SpearWall(Vector3 direction, int count, float spacing, float firstDelay, float step, float radius, float damage, float knockback)
        {
            direction.y = 0f;
            direction.Normalize();
            for (int i = 0; i < count; i++)
                SpawnBurst(transform.position + direction * (1.4f + i * spacing), radius, firstDelay + i * step, damage, knockback);
        }

        /// <summary>Anel de explosões ao redor de um ponto (só o centro e o lado de fora ficam seguros).</summary>
        protected void SpearRing(Vector3 center, int count, float ringRadius, float radius, float delay, float damage, float knockback)
        {
            float offset = Random.Range(0f, 360f);
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, offset + i * 360f / count, 0f) * Vector3.forward;
                SpawnBurst(center + direction * ringRadius, radius, delay, damage, knockback);
            }
        }

        /// <summary>Círculo no chão que explode depois de <paramref name="delay"/> segundos, independente da ação atual.</summary>
        protected void SpawnBurst(Vector3 center, float radius, float delay, float damage, float knockback) =>
            StartCoroutine(BurstRoutine(center, radius, delay, damage, knockback));

        IEnumerator BurstRoutine(Vector3 center, float radius, float delay, float damage, float knockback)
        {
            var anchor = new GameObject("Neti_Explosao").transform;
            anchor.position = new Vector3(center.x, transform.position.y + _footOffset, center.z);
            var telegraph = new AttackTelegraph(anchor, groundOffset, attackAreaMaterial);
            Color warning = spectralColor;
            warning.a = 0.5f;
            telegraph.ShowSector(360f, radius, warning);
            float start = Time.time;
            while (Time.time - start < delay)
            {
                if (Dead)
                {
                    Destroy(anchor.gameObject);
                    yield break;
                }
                telegraph.SetProgress((Time.time - start) / delay);
                yield return null;
            }
            telegraph.SetProgress(1f);
            telegraph.SetColor(damage > 0f ? activeAttackColor : spectralColor);
            if (damage > 0f && PlayerAlive && !PlayerHidden && IsSameFloor() && FlatDistance(player.position, center) <= radius + PlayerRadius)
            {
                Vector3 direction = player.position - center;
                direction.y = 0f;
                direction = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector3.forward;
                PlayerHealth.TakeDamage(new DamageInfo(damage, center, direction, knockback, gameObject));
            }
            yield return new WaitForSeconds(0.2f);
            Destroy(anchor.gameObject);
        }

        protected IEnumerator Recover(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                FacePlayer(360f);
                yield return null;
            }
        }
    }
}
