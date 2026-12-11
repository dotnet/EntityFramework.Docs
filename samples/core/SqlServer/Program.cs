using System.Threading.Tasks;

namespace SqlServer;

public class Program
{
    private static async Task Main()
    {
        await Functions.ParseSample.Run();
        await Indexes.ChangingIndexSample.Run();
        await TemporalTables.TemporalTablesSample.Run();
        await VectorSearch.VectorSearchSample.Run();
        await FullTextSearch.FullTextSearchSample.Run();
    }
}
