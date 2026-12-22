using System.Numerics.Tensors;
using System.Runtime.CompilerServices;

namespace Brollo.Faces.Tests;

public sealed class FaceRecognitionTests
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(SourceFolder(), "..", ".."));

    [Fact]
    public void A_face_is_found_with_its_points()
    {
        using var detector = new FaceDetector(ModelPath("face-detector-full-range.onnx"));

        var face = Assert.Single(detector.Detect(LoadPhoto("person-a-2013.jpg")));

        var (leftEye, rightEye, nose, mouth) = (face.Points[0], face.Points[1], face.Points[2], face.Points[3]);
        Assert.InRange(face.Width, 80, 200);
        Assert.True(leftEye.X < nose.X && nose.X < rightEye.X);
        Assert.True(leftEye.Y < nose.Y && nose.Y < mouth.Y);
        Assert.All(face.Points, point => Assert.True(
            point.X > face.X && point.X < face.X + face.Width && point.Y > face.Y && point.Y < face.Y + face.Height));
    }

    [Fact]
    public void Photos_without_people_have_no_faces()
    {
        using var detector = new FaceDetector(ModelPath("face-detector-full-range.onnx"));

        Assert.All(["forest.jpg", "cat.jpg", "pizza.jpg", "city-night.jpg"], name =>
            Assert.Empty(detector.Detect(RgbImage.Load(Path.Combine(Root, "tests", "reference", "images", name)))));
    }

    [Fact]
    public void The_same_person_is_more_similar_than_another_person()
    {
        using var detector = new FaceDetector(ModelPath("face-detector-full-range.onnx"));
        using var encoder = new FaceEncoder(ModelPath("face-encoder.onnx"));
        float[] Embed(string name)
        {
            var photo = LoadPhoto(name);
            return encoder.Embed(photo, Assert.Single(detector.Detect(photo)));
        }

        var (first, second, other) = (Embed("person-a-2009.jpg"), Embed("person-a-2013.jpg"), Embed("person-b.jpg"));

        Assert.Equal(1, TensorPrimitives.Norm(first), tolerance: 1e-3);
        Assert.InRange(TensorPrimitives.Dot(first, second), 0.5f, 1f);
        Assert.InRange(TensorPrimitives.Dot(first, other), -1f, 0.25f);
    }

    private static RgbImage LoadPhoto(string name) =>
        RgbImage.Load(Path.Combine(Root, "tests", "reference", "faces", name));

    private static string ModelPath(string file)
    {
        var path = Path.Combine(Root, "models", "faces", file);
        Assert.SkipUnless(File.Exists(path), $"{file} is missing, see README.md.");
        return path;
    }

    private static string SourceFolder([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
