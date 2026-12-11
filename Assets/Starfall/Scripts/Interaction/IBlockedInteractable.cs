namespace Starfall.Interaction
{
    /// <summary>
    /// Optional extra for an IInteractable that can be seen but not used yet (e.g. a device that needs
    /// a tool). While CanInteract is false and BlockedPrompt is not empty, the interactor shows the
    /// prompt without the key hint, and pressing the key calls InteractBlocked() (feedback only).
    /// </summary>
    public interface IBlockedInteractable
    {
        /// <summary>Why it cannot be used, e.g. "Requires Hammer". Null or empty when not blocked.</summary>
        string BlockedPrompt { get; }

        void InteractBlocked();
    }
}
