namespace TimeTrace.Core;

public interface ISessionStore
{
    /// <summary>
    /// Inserts or updates sessions by id, all or nothing. A session with no duration is removed,
    /// because it can be saved while running and later turn out to have been idle.
    /// </summary>
    void Save(IReadOnlyCollection<UsageSession> sessions);
}
