using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Tests.Dump;

internal static class TestPages
{
    public static WikiPage Page(int id, string title, string text = "", string? redirect = null, int ns = WikiNamespace.Main) =>
        new(id, ns, title, redirect, id, DateTimeOffset.UnixEpoch, text);

    public static WikiPage Category(int id, string name, string text = "", string? redirect = null) =>
        Page(id, "Category:" + name, text, redirect, WikiNamespace.Category);
}
