using Codigo4.Core;
using Codigo4.Player;
using UnityEngine;

namespace Codigo4.Patrol
{
    /// <summary>Una prueba que se recoge del piso (el arma que suelta un sospechoso). Está oculta hasta que cae.</summary>
    public sealed class EvidenceItem : Interactable
    {
        [SerializeField] private string id = "prueba";
        [SerializeField] private string label = "Prueba";

        public string Id => id;
        public string Label => label;

        /// <summary>Cayó al piso y todavía no se recogió.</summary>
        public bool OnFloor { get; private set; }

        public bool Collected { get; private set; }

        /// <summary>Queda en el piso, en ese punto.</summary>
        public void Drop(Vector3 position)
        {
            if (Collected) return;
            var p = position;
            p.y = Mathf.Max(0.04f, transform.position.y);
            transform.position = p;
            OnFloor = true;
            gameObject.SetActive(true);
        }

        public override InteractionPrompt GetPrompt(AgentGear agent) =>
            OnFoot ? new InteractionPrompt($"Recoger {label.ToLowerInvariant()} (prueba)", true) : InteractionPrompt.None;

        private bool OnFoot => OnFloor && !Collected;

        public override void Interact(AgentGear agent)
        {
            var director = CaseDirector.Current;
            if (director == null) return;
            director.Collect(this);
        }

        /// <summary>El director la dio por recogida: desaparece del piso.</summary>
        public void MarkCollected()
        {
            Collected = true;
            OnFloor = false;
            gameObject.SetActive(false);
        }
    }
}
