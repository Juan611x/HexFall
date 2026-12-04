namespace HexFall.Net
{
    // Who the server validates. Only the server judges movement. On a dedicated server every player is a
    // remote client's. On a host the local player's owner is the server itself: there is no remote owner to
    // correct and a correction would fight the local simulation, so it is skipped unless asked for (the tests
    // ask, to exercise the server path without a second process).
    public static class MovementValidationRules
    {
        public static bool Validates(bool isServer, bool isOwner, bool validateHost) => isServer && (!isOwner || validateHost);
    }
}
