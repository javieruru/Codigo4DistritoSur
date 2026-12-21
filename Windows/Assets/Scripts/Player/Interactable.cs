using UnityEngine;

namespace Codigo4.Player
{
    /// <summary>Lo que se muestra cerca de un objeto: la acción que hace la tecla de interactuar. Si no está disponible solo se informa.</summary>
    public readonly struct InteractionPrompt
    {
        public InteractionPrompt(string text, bool available)
        {
            Text = text;
            Available = available;
        }

        public string Text { get; }
        public bool Available { get; }
        public bool IsEmpty => string.IsNullOrEmpty(Text);

        public static InteractionPrompt None => default;
    }

    /// <summary>
    /// Un objeto con el que el agente puede interactuar con la tecla E (casillero, base de cámaras, más adelante puertas,
    /// baúl y asientos). El texto de la acción sale del estado actual del objeto y del agente.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        public abstract InteractionPrompt GetPrompt(AgentGear agent);

        public abstract void Interact(AgentGear agent);
    }
}
