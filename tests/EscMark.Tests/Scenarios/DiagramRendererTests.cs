using System.Xml.Linq;
using EscMark.Diagrams;
using EscMark.Diagrams.Abstractions;
using Xunit;

namespace EscMark.Tests.Scenarios;

[Trait("Category", "Functional")]
public sealed class DiagramRendererTests
{
    private readonly IDiagramRenderer _renderer = DiagramRendererFactory.CreateDefault();

    [Fact]
    public void Flowchart_TopDown_WithSubgraphShapesCyclesAndClassDef_ProducesValidSvgAndThemeVariants()
    {
        const string source = """
            flowchart TD
                %% Entry point
                subgraph Core ["Processing Pipeline"]
                    A([Start Request]) --> B{Valid?}
                    B -->|Yes| C[Parse Input]
                    B -->|No| D((Error))
                    C --> E[(Database)]
                    C -.-> B
                end
                E ==> F[[Complete]]
                classDef warn fill:#4A3A1E,stroke:#D7BA7D,color:#FFFFFF
                class D warn
            """;

        var dark = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "flowchart");
        var light = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultLight), "flowchart");

        Assert.Contains("Processing Pipeline", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("Start Request", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("Valid?", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("Parse Input", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("Yes", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("No", dark.Svg, StringComparison.Ordinal);
        Assert.Contains("#4A3A1E", dark.Svg, StringComparison.Ordinal);
        Assert.NotEqual(dark.Svg, light.Svg);
        Assert.Contains(DiagramThemeColors.DefaultDark.Background.ToSvgHex(), dark.Svg, StringComparison.Ordinal);
        Assert.Contains(DiagramThemeColors.DefaultLight.Background.ToSvgHex(), light.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Flowchart_LeftRight_WithChainedAndFanOutEdges_ProducesValidSvg()
    {
        const string source = """
            graph LR
                A[Alpha] & B[Beta] --> C{Join} --> D(Done)
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "flowchart");
        Assert.Contains("Alpha", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Beta", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Join", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Done", rendered.Svg, StringComparison.Ordinal);
        Assert.True(rendered.WidthPx > rendered.HeightPx);
    }

    [Fact]
    public void SequenceDiagram_WithActorsActivationNotesSelfMessageAndFragments_ProducesValidSvg()
    {
        const string source = """
            sequenceDiagram
                actor User
                participant API as Gateway API
                participant DB as Postgres
                User->>+API: POST /login
                API->>API: Validate Token
                Note right of API: Check rate limit
                alt Credentials valid
                    API->>+DB: SELECT user
                    DB-->>-API: User row
                    API-->>User: 200 OK
                else Invalid
                    API-->>User: 401 Unauthorized
                end
                loop Retry policy
                    User->>API: GET /status
                end
                deactivate API
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "sequence");
        Assert.Contains("User", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Gateway API", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Validate Token", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Check rate limit", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("alt", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("loop", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("200 OK", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void StateDiagram_V2_WithCompositeAndPseudoStates_ProducesValidSvg()
    {
        const string source = """
            stateDiagram-v2
                [*] --> Idle
                Idle --> Active : Start
                state Active {
                    [*] --> Running
                    Running --> Paused : Pause
                    Paused --> Running : Resume
                }
                Active --> [*] : Stop
                Idle : Waiting for input
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "state");
        Assert.Contains("Idle", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Active", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Running", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Waiting for input", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Start", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<circle", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void ClassDiagram_WithCompartmentsStereotypesAndRelations_ProducesValidSvg()
    {
        const string source = """
            classDiagram
                class IDocument {
                    <<interface>>
                    +string Title
                    +Render() string
                }
                class MarkdownDocument {
                    -string _source
                    +Render() string
                    +FormatTables() void
                }
                class Parser {
                    +Parse(string text) Block[]
                }
                IDocument <|.. MarkdownDocument : implements
                MarkdownDocument "1" *-- "1" Parser : uses
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "class");
        Assert.Contains("IDocument", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("MarkdownDocument", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("&lt;&lt;interface&gt;&gt;", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("+FormatTables() void", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("implements", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void ErDiagram_WithEntitiesKeyBadgesAndCrowsFoot_ProducesValidSvg()
    {
        const string source = """
            erDiagram
                CUSTOMER {
                    uuid id PK
                    string email UK
                    string name
                }
                ORDER {
                    uuid id PK
                    uuid customer_id FK
                    decimal total
                }
                CUSTOMER ||--o{ ORDER : "places"
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "er");
        Assert.Contains("CUSTOMER", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("ORDER", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("PK", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("FK", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("places", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("er-zero-many", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void PieChart_WithTitleAndShowData_ProducesValidSvg()
    {
        const string source = """
            pie showData
                title Build Time Breakdown
                "Compile" : 45
                "Link" : 35
                "Tests" : 20
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark), "pie");
        Assert.Contains("Build Time Breakdown", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("Compile", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("45%", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<path", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid_UnsupportedDiagramType_ReturnsUnsupportedResult()
    {
        const string source = """
            sankey-beta
                A,B,10
            """;

        var result = _renderer.Render(DiagramKind.Mermaid, source, DiagramThemeColors.DefaultDark);
        var unsupported = Assert.IsType<DiagramRenderResult.Unsupported>(result);
        Assert.Equal("sankey-beta", unsupported.DiagramType);
        Assert.NotEmpty(unsupported.Reason);
    }

    [Theory]
    [InlineData(@"\frac{-b \pm \sqrt{b^2 - 4ac}}{2a}")]
    [InlineData(@"\sum_{i=1}^{n} x_i^2 = \int_0^\infty e^{-t} \, dt")]
    [InlineData(@"\begin{pmatrix} a & b \\ c & d \end{pmatrix}")]
    [InlineData(@"f(x) = \begin{cases} x^2 & x \geq 0 \\ -x & x < 0 \end{cases}")]
    [InlineData(@"\forall x \in \mathbb{R}, \quad \hat{x} \approx \bar{x}")]
    public void MathDisplay_ProducesValidWellFormedSvg(string latex)
    {
        var rendered = AssertRendered(_renderer.Render(DiagramKind.MathDisplay, latex, DiagramThemeColors.DefaultDark), "math");
        Assert.True(rendered.WidthPx > 0);
        Assert.True(rendered.HeightPx > 0);
    }

    [Fact]
    public void MathDisplay_QuadraticFormula_ContainsFractionLineAndRadicalPath()
    {
        var rendered = AssertRendered(
            _renderer.Render(DiagramKind.MathDisplay, @"\frac{-b \pm \sqrt{b^2 - 4ac}}{2a}", DiagramThemeColors.DefaultLight),
            "math");

        Assert.Contains("<line", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("<path", rendered.Svg, StringComparison.Ordinal);
        Assert.Contains("\u00B1", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void TransparentBackground_OmitsOpaqueCanvasRect()
    {
        DiagramThemeColors transparentTheme = new()
        {
            Background = new DiagramColor(0, 0, 0, 0),
            Surface = DiagramThemeColors.DefaultDark.Surface,
            Border = DiagramThemeColors.DefaultDark.Border,
            TextPrimary = DiagramThemeColors.DefaultDark.TextPrimary,
            TextSecondary = DiagramThemeColors.DefaultDark.TextSecondary,
            AccentPrimary = DiagramThemeColors.DefaultDark.AccentPrimary,
            AccentSecondary = DiagramThemeColors.DefaultDark.AccentSecondary,
            AccentSuccess = DiagramThemeColors.DefaultDark.AccentSuccess,
            AccentWarning = DiagramThemeColors.DefaultDark.AccentWarning,
            AccentDanger = DiagramThemeColors.DefaultDark.AccentDanger,
            IsDark = true,
        };

        var rendered = AssertRendered(
            _renderer.Render(DiagramKind.Mermaid, "flowchart LR\n  A --> B", transparentTheme),
            "flowchart");

        Assert.DoesNotContain("x=\"0\" y=\"0\" width=", rendered.Svg, StringComparison.Ordinal);
    }

    [Fact]
    public void PieDiagram_InlineTitleOnHeaderLine_AppearsInSvg()
    {
        const string src = """
            pie title Frame Budget
              "Layout" : 20
              "Raster" : 80
            """;

        var rendered = AssertRendered(_renderer.Render(DiagramKind.Mermaid, src, DiagramThemeColors.DefaultDark), "pie");
        Assert.Contains("Frame Budget", rendered.Svg, StringComparison.Ordinal);
    }

    private static DiagramRenderResult.Rendered AssertRendered(DiagramRenderResult result, string expectedType)
    {
        var rendered = Assert.IsType<DiagramRenderResult.Rendered>(result);
        Assert.Equal(expectedType, rendered.DiagramType);
        Assert.True(rendered.WidthPx > 0, $"Expected positive WidthPx for {expectedType}");
        Assert.True(rendered.HeightPx > 0, $"Expected positive HeightPx for {expectedType}");
        Assert.StartsWith("<svg", rendered.Svg.TrimStart(), StringComparison.Ordinal);

        var doc = XDocument.Parse(rendered.Svg);
        Assert.NotNull(doc.Root);
        Assert.Equal("svg", doc.Root.Name.LocalName);
        return rendered;
    }
}
