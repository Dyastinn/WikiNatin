namespace WikiNatin.Data;

// A word or short phrase on pages about the same thing. "VPN" and "vpn" are one tag. It is gone when no page has it.
public class Tag
{
    public long Id { get; set; }
    public required string Name { get; set; }

    // The name in lowercase, filled in by the database.
    public string Key { get; private set; } = null!;
}
