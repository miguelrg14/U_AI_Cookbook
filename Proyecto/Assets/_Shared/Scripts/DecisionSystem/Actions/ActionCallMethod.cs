// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Action that sends a message (calls a method by name) to a GameObject, this one by default. Lets a decision
    ///     tree drive any behaviour script without writing an action class for each method.
    /// </summary>
    public class ActionCallMethod : IAction
    {
        [Tooltip("Receives the message. Empty: this GameObject")]
        public GameObject eventReceiver;

        [Tooltip("Name of the method to call")]
        public string message;

        [Tooltip("Optional argument for the method")]
        public GameObject objectParameter;

        public override void Act()
        {
            GameObject receiver = eventReceiver != null ? eventReceiver : gameObject;
            if (objectParameter != null) receiver.SendMessage(message, objectParameter, SendMessageOptions.DontRequireReceiver);
            else receiver.SendMessage(message, SendMessageOptions.DontRequireReceiver);
        }
    }
}
