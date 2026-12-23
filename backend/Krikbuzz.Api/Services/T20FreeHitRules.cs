namespace Krikbuzz.Api.Services;

public static class T20FreeHitRules
{
    public static bool IsNextDeliveryFreeHit(
        bool previousWasFreeHit,
        bool previousWasLegal,
        string? previousExtraType) =>
        previousExtraType == "noBall" || (previousWasFreeHit && !previousWasLegal);
}
