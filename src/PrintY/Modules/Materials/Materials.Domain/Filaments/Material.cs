namespace Materials.Domain.Filaments;

/// <summary>What a filament is made of. Stored and sent as the name, so the order of the values never matters.</summary>
public enum Material
{
    PLA,
    ABS,
    PETG,
    TPU,
    Nylon,
    Wood,
    Carbon,
    Metal,
    Other,
}
