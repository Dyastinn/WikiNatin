using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace WikiNatin.Web.Features.Shared;

public enum IconName
{
    ArchiveRestore,
    ArrowUp,
    Baseline,
    Bold,
    Check,
    ChevronDown,
    ChevronLeft,
    ChevronRight,
    CircleCheck,
    CircleQuestionMark,
    Code,
    Copy,
    Download,
    EllipsisVertical,
    FileText,
    Folder,
    GripVertical,
    Highlighter,
    History,
    House,
    Image,
    Info,
    Italic,
    KeyRound,
    LayoutTemplate,
    Library,
    Link,
    List,
    ListOrdered,
    Lock,
    LogOut,
    Maximize2,
    Move,
    PanelLeft,
    Paperclip,
    Pencil,
    Pin,
    PinOff,
    Plus,
    Redo2,
    ScrollText,
    Search,
    Settings,
    Shield,
    SquareCode,
    Star,
    StarOff,
    Strikethrough,
    Table,
    TableOfContents,
    Tag,
    TextQuote,
    Trash2,
    Underline,
    Undo2,
    Users,
    X,
}

// <wiki-icon name="Plus" /> shows wwwroot/icons/plus.svg in the color of the text around it.
[HtmlTargetElement("wiki-icon", TagStructure = TagStructure.NormalOrSelfClosing)]
public partial class IconTagHelper : TagHelper
{
    public IconName Name { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"icon icon-{GetFileName()}");
        output.Attributes.SetAttribute("aria-hidden", "true");
    }

    // Undo2 becomes undo-2, like the file.
    private string GetFileName() => WordStart().Replace(Name.ToString(), "-$0").ToLowerInvariant();

    [GeneratedRegex("(?<!^)([A-Z]|[0-9])")]
    private static partial Regex WordStart();
}
