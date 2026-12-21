using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>
    /// La puerta de la cámara de frío. Está trabada del lado de afuera y Martín no puede abrirla desde adentro. Mientras está
    /// cerrada se oyen golpes metálicos: esa es una de las tres pistas (las otras: lo que dice la cajera y la planilla del
    /// personal). Si se la abre, Martín sale. La puerta gira sobre su bisagra.
    /// </summary>
    public sealed class ColdRoomDoor : Interactable
    {
        public const float KnockEverySeconds = 7f;
        public const float KnockHearingDistance = 16f;

        [SerializeField] private Transform panel;
        [SerializeField] private float openAngle = -105f;
        [SerializeField] private Transform knockPoint;

        private float _angle;
        private float _nextKnock = 2f;

        public bool IsOpen { get; private set; }
        public int KnocksPlayed { get; private set; }

        /// <summary>Cuántos grados abrió la puerta (0 = cerrada).</summary>
        public float Angle => _angle;

        private void Update()
        {
            var target = IsOpen ? openAngle : 0f;
            if (!Mathf.Approximately(_angle, target))
            {
                _angle = Mathf.MoveTowards(_angle, target, 240f * Time.deltaTime);
                if (panel != null) panel.localRotation = Quaternion.Euler(0f, _angle, 0f);
            }

            var director = CaseDirector.Current;
            if (IsOpen || director == null || !director.CaseLive || !director.MartinTrapped) return;
            _nextKnock -= Time.deltaTime;
            if (_nextKnock > 0f) return;
            _nextKnock = KnockEverySeconds;
            Knock(director);
        }

        private void Knock(CaseDirector director)
        {
            KnocksPlayed++;
            var at = knockPoint != null ? knockPoint.position : transform.position;
            SoundBank.PlayAt(PatrolSoundKind.Knock, at, 1f, 45f);
            if (Vector3.Distance(director.AgentPosition, at) <= KnockHearingDistance) director.OnKnocksHeard();
        }

        public override InteractionPrompt GetPrompt(AgentGear agent)
        {
            var director = CaseDirector.Current;
            if (IsOpen || director == null || !director.CaseLive) return InteractionPrompt.None;
            return new InteractionPrompt("Abrir la cámara de frío", true);
        }

        public override void Interact(AgentGear agent)
        {
            if (IsOpen) return;
            IsOpen = true;
            CaseDirector.Current?.OnColdRoomOpened();
        }

        /// <summary>Abre sin animar (para pruebas).</summary>
        public void ForceOpen()
        {
            IsOpen = true;
            _angle = openAngle;
            if (panel != null) panel.localRotation = Quaternion.Euler(0f, _angle, 0f);
        }
    }
}
