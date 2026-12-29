namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// One image of an icon: the size bytes of its directory entry and the image it points at.
public sealed record IconImage(byte Width, byte Height, byte[] Content);
