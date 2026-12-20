using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Test.WebService;

internal static class HostOnnxTest
{
    // ONNX IR 8, opset 13. Identity maps one float tensor x[1] to y[1].
    private const string IdentityModel =
        "08083A370A100A017812017922084964656E74697479120167" +
        "5A0F0A0178120A0A08080112040A020801620F0A0179120A0A08080112040A0208014202100D";

    public static void Run()
    {
        using var session = new InferenceSession(Convert.FromHexString(IdentityModel));
        var input = NamedOnnxValue.CreateFromTensor("x", new DenseTensor<float>(new[] { 42f }, new[] { 1 }));
        using var output = session.Run(new[] { input });
        if (output.Single().AsTensor<float>().Single() != 42f)
            throw new InvalidOperationException("Unexpected host ONNX result.");
        var version = OrtEnv.Instance().GetVersionString();
        if (version != "1.23.2") throw new InvalidOperationException($"Unexpected host ONNX version {version}.");
        Console.WriteLine($"Host ONNX {version} inference passed.");
    }
}
