namespace SE.GOV.MM.Integration.Core.Exceptions;

/// <summary>What went wrong, so callers can handle cases without parsing the message.</summary>
public enum MinaMeddelandenError
{
    /// <summary>The sender in the delivery header is not among the registered senders.</summary>
    SenderNotRegistered,

    /// <summary>FaR returned no status for the recipient.</summary>
    RecipientNotReachable,

    /// <summary>The recipient does not accept messages from this sender.</summary>
    SenderNotAccepted,

    /// <summary>The recipient has no mailbox (no service supplier address) in FaR.</summary>
    RecipientHasNoMailbox,

    /// <summary>No certificate matched the configured file or store lookup.</summary>
    CertificateNotFound,

    /// <summary>The certificate has no usable RSA private key.</summary>
    CertificateMissingPrivateKey,

    /// <summary>Required configuration is missing or invalid.</summary>
    InvalidConfiguration,
}

/// <summary>
/// Thrown for business and configuration errors detected by this library. Transport errors from the
/// services (for example <c>System.ServiceModel.CommunicationException</c>) are passed through unchanged.
/// </summary>
public class MinaMeddelandenException(MinaMeddelandenError error, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public MinaMeddelandenError Error { get; } = error;
}
