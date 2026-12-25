using Game.Server.Data;

namespace Game.Server.Box;

/// <summary>Stands in for Change.MustSucceedAsync, which T-042 is about to bring. Goes away with it.</summary>
internal static class Until042
{
    public static async Task<T> MustSucceedAsync<T>(this Change change, Func<Task<T>> work)
    {
        try
        {
            return await work();
        }
        catch (Exception e)
        {
            change.Fail(e);
            throw;
        }
    }
}
