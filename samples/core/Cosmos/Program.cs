using System.Threading.Tasks;
using Cosmos.ModelBuilding;

namespace Cosmos;

public class Program
{
    private static async Task Main()
    {
        await Sample.Run();
        await ComplexTypes.ComplexTypesSample.Run();
        await Querying.CastsSample.Run();
        await Saving.SavingSample.Run();
        await UnstructuredData.Sample.Run();
    }
}
