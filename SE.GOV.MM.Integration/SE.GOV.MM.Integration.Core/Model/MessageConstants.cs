namespace SE.GOV.MM.Integration.Core.Model;

/// <summary>XML namespaces used in Mina meddelanden messages.</summary>
public static class MessageNamespaces
{
    /// <summary>Default namespace for SignedDelivery and SealedDelivery, version 3.</summary>
    public const string V3 = "http://minameddelanden.gov.se/schema/Message/v3";
}

/// <summary>Element names that signatures are placed after.</summary>
public static class TagNames
{
    /// <summary>The Delivery element in a SignedDelivery; the sender's signature follows it.</summary>
    public const string Delivery = "Delivery";

    /// <summary>The Seal element in a SealedDelivery; the seal signature follows it.</summary>
    public const string Seal = "Seal";
}
