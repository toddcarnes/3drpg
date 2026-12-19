// <copyright file="PrototypeApp.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace UI.TUI;

using Spectre.Console;

/// <summary>Throwaway UI prototype harness comparing three radically different TUI layouts.</summary>
internal sealed class PrototypeApp
{
    private readonly bool once;
    private int variant;
    private bool combat;

    public PrototypeApp(string? initialVariant, string? initialMode, bool once)
    {
        this.variant = initialVariant?.ToUpperInvariant() switch
        {
            "B" => 1,
            "C" => 2,
            _ => 0,
        };
        this.combat = string.Equals(initialMode, "combat", StringComparison.OrdinalIgnoreCase);
        this.once = once;
    }

    public void Run()
    {
        if (this.once)
        {
            this.Render();
            return;
        }

        while (true)
        {
            this.Render();
            var key = Console.ReadKey(intercept: true);
            switch (key.Key)
            {
                case ConsoleKey.Q:
                case ConsoleKey.Escape:
                    return;
                case ConsoleKey.D1:
                case ConsoleKey.A:
                    this.variant = 0;
                    break;
                case ConsoleKey.D2:
                case ConsoleKey.B:
                    this.variant = 1;
                    break;
                case ConsoleKey.D3:
                case ConsoleKey.C:
                    this.variant = 2;
                    break;
                case ConsoleKey.LeftArrow:
                    this.variant = (this.variant + 2) % 3;
                    break;
                case ConsoleKey.RightArrow:
                    this.variant = (this.variant + 1) % 3;
                    break;
                case ConsoleKey.M:
                case ConsoleKey.Tab:
                    this.combat = !this.combat;
                    break;
            }
        }
    }

    private void Render()
    {
        if (!Console.IsOutputRedirected)
        {
            AnsiConsole.Clear();
        }

        switch (this.variant)
        {
            case 0:
                this.RenderDashboard();
                break;
            case 1:
                this.RenderGoldBox();
                break;
            default:
                this.RenderFocusedStack();
                break;
        }

        var variantName = this.variant switch
        {
            0 => "A (Persistent Dashboard)",
            1 => "B (DOS Gold Box)",
            _ => "C (Focused Screen Stack)",
        };
        var mode = this.combat ? "Combat" : "Exploration";
        AnsiConsole.Write(new Panel($"[black on yellow] PROTOTYPE UI [/] Variant [bold]{variantName}[/]  Mode [bold]{mode}[/]  [grey][[1/2/3/A/B/C/←/→]] switch   [[M/Tab]] explore/combat   [[Q/Esc]] quit[/]")
        {
            Border = BoxBorder.Heavy,
            BorderStyle = new Style(Color.Yellow),
        });
    }

    private void RenderDashboard()
    {
        var root = new Layout("Root")
            .SplitRows(
                new Layout("Header").Size(3),
                new Layout("Body"),
                new Layout("CommandBar").Size(3));
        root["Body"].SplitColumns(
            new Layout("Party").Size(32),
            new Layout("Center").SplitRows(
                new Layout("Viewport"),
                new Layout("Log").Size(9)),
            new Layout("Actions").Size(30));

        root["Header"].Update(new Panel("[bold yellow]Collapsed Watchtower[/]  •  Round 2  |  Clock 00:02:19  |  Torch 42m  |  Party 3/6  |  Scene: Dungeon")
        {
            Border = BoxBorder.Rounded,
        });
        root["Party"].Update(PartyPanel("PERSISTENT PARTY SIDEBAR"));
        root["Center"]["Viewport"].Update(this.ViewportPanel("MAIN VIEWPORT"));
        root["Center"]["Log"].Update(LogPanel(8, "EVENT LOG"));
        root["Actions"].Update(this.ModePanel());
        root["CommandBar"].Update(new Panel("[bold]Commands[/]: [[1]] Move  [[2]] Search  [[3]] Rest  [[4]] Inventory  [[5]] Character  [[6]] Cast  [[7]] End Turn  |  [grey]Hints: vim keys / arrows / Enter[/]")
        {
            Border = BoxBorder.Rounded,
        });
        AnsiConsole.Write(root);
    }

    private void RenderGoldBox()
    {
        var root = new Layout("Root")
            .SplitRows(
                new Layout("Header").Size(3),
                new Layout("PartyStrip").Size(6),
                new Layout("Viewport").Size(13),
                new Layout("Log"),
                new Layout("CommandMenu").Size(4));
        root["Header"].Update(new Panel("[bold yellow on blue] DUNGEON DELVE [/] [grey]Collapsed Watchtower  •  Level 1  •  Time 00:02:19  •  Gold 14 gp[/]")
        {
            Border = BoxBorder.Square,
        });
        root["PartyStrip"].Update(GoldBoxParty());
        root["Viewport"].Update(this.ViewportPanel("CENTER VIEWPORT"));
        root["Log"].Update(LogPanel(6, "MESSAGE LOG"));
        root["CommandMenu"].Update(new Panel(this.combat
            ? "[bold]1[/] ATTACK  [bold]2[/] CAST  [bold]3[/] MOVE  [bold]4[/] DODGE  [bold]5[/] USE ITEM  [bold]6[/] END TURN"
            : "[bold]1[/] MOVE  [bold]2[/] LOOK  [bold]3[/] SEARCH  [bold]4[/] REST  [bold]5[/] INVENTORY  [bold]6[/] CHARACTER"));
        AnsiConsole.Write(root);
    }

    private void RenderFocusedStack()
    {
        var modeTitle = this.combat ? "COMBAT" : "EXPLORATION";
        var root = new Layout("Root")
            .SplitRows(
                new Layout("Header").Size(3),
                new Layout("Status").Size(3),
                new Layout("Content"),
                new Layout("Hint").Size(3));
        root["Header"].Update(new Panel($"[bold yellow]◆ {modeTitle} ◆[/]  [grey]Collapsed Watchtower • Round {(this.combat ? 2 : 0)} • Clock 00:02:19 • Torch 42m[/]")
        {
            Border = BoxBorder.None,
        });
        root["Status"].Update(new Panel("[bold yellow]LOCATION[/] Collapsed Watchtower — Ember Hall   [bold yellow]OBJECTIVE[/] Find the watchtower sigil   [bold yellow]NOISE[/] Quiet")
        {
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Grey),
        });

        if (this.combat)
        {
            root["Content"].SplitRows(
                new Layout("Initiative").Size(4),
                new Layout("Battle").Size(11),
                new Layout("ActionPanel").Size(7),
                new Layout("CombatLog"));
            root["Content"]["Initiative"].Update(InitiativePanel());
            root["Content"]["Battle"].Update(this.ViewportPanel("BATTLE MAP — TARGET SELECTION"));
            root["Content"]["ActionPanel"].Update(new Panel("[bold]ARIA (Fighter)[/]  HP 24/28  AC 17  Temp 0  Exhaustion 0  Action [green]●[/]  Bonus [green]●[/]  Reaction [green]●[/]  Move 25/30 ft\n[bold]Selected target:[/] Goblin Scout [red]HP 7/12[/] [grey](press Tab to cycle, Enter confirm)[/]\n[bold]Hotkeys:[/] [[1]] Attack  [[2]] Cast Spell  [[C]] Cunning Action  [[M]] Move  [[D]] Dodge  [[E]] End Turn")
            {
                Border = BoxBorder.Rounded,
                BorderStyle = new Style(Color.Yellow),
            });
            root["Content"]["CombatLog"].Update(LogPanel(4, "COMBAT LOG"));
        }
        else
        {
            root["Content"].SplitRows(
                new Layout("Map").Size(13),
                new Layout("Describe").Size(4),
                new Layout("PartyStrip").Size(5),
                new Layout("Log"));
            root["Content"]["Map"].Update(this.ViewportPanel("EXPLORATION MAP"));
            root["Content"]["Describe"].Update(new Panel("[bold]Collapsed Watchtower[/]\nCold wind moans through a broken trapdoor. A goblin scout crouches by a heavy chest across the hall. [grey]Exits: north (broken stair), east (dark corridor)[/]"));
            root["Content"]["PartyStrip"].Update(CompactPartyPanel());
            root["Content"]["Log"].Update(LogPanel(4, "RECENT EVENTS"));
        }

        root["Hint"].Update(new Panel("[grey]Focused screen stack: only the current screen owns the viewport. [[1]] Explore  [[2]] Combat  [[3]] Inventory  [[4]] Character  [[Tab]] Switch prototype mode  [[Q]] Quit prototype[/]")
        {
            Border = BoxBorder.None,
        });
        AnsiConsole.Write(root);
    }

    private Panel ViewportPanel(string title)
    {
        var lines = new List<string>();
        if (this.combat)
        {
            lines.Add("[grey]           12 squares wide (5 ft each)            [/]");
            lines.Add("  [grey]############[/]");
            lines.Add("  [grey]#[/]...[red]g[/]..[grey]#[/].....[red]G[/][grey]#[/]");
            lines.Add("  [grey]#[/]..[yellow]@[/]..[grey]#[/]..[green]T[/]..[grey]#[/]");
            lines.Add("  [grey]#[/]...[yellow]E[/]..[grey]+[/].....[grey]#[/]");
            lines.Add("  [grey]############[/]");
            lines.Add("  [green]@ Aria[/] [yellow]E Elara[/] [red]g Goblin Scout[/] [red]G Goblin Boss[/] [green]T Chest[/] [grey]+ Door[/]");
        }
        else
        {
            lines.Add("  [grey]#############[/]");
            lines.Add("  [grey]#[/].....[grey]#[/]..[red]g[/]..[grey]#[/]");
            lines.Add("  [grey]#[/].[yellow]@[/]..[grey]#[/].....[grey]#[/]");
            lines.Add("  [grey]#[/].....[grey]+[/]..[green]T[/]..[grey]#[/]");
            lines.Add("  [grey]#[/]..[yellow]E[/]..[grey]#[/].....[grey]#[/]");
            lines.Add("  [grey]#[/].....[grey]#[/].....[grey]#[/]");
            lines.Add("  [grey]#############[/]");
            lines.Add("  [grey]@ party[/]  [green]T chest[/]  [red]g goblin[/]  [grey]+ door[/]  [grey]? search[/]");
        }

        lines.Add(string.Empty);
        lines.Add("[grey]Bright Light [yellow]●[/] 10 ft   Dim Light [yellow]○[/] 20 ft   Darkness [grey]·[/] beyond[/]");
        return new Panel(string.Join('\n', lines))
        {
            Header = new PanelHeader(title),
            Border = this.variant == 1 ? BoxBorder.Double : BoxBorder.Rounded,
            Expand = true,
        };
    }

    private Panel PartyPanel(string title)
    {
        var lines = new[]
        {
            "[bold yellow]Aria[/] — Fighter 1",
            "HP [green]24[/]/28   AC 17",
            "[grey]Action ●  Bonus ●  Reaction ●[/]",
            "[grey]Second Wind 1/2[/]",
            string.Empty,
            "[bold cyan]Elara[/] — Wizard 1",
            "HP [green]16[/]/16   AC 12",
            "[grey]Slots ● ●   Concentration: Detect Magic[/]",
            string.Empty,
            "[bold magenta]Borin[/] — Rogue 1",
            "HP [green]21[/]/21   AC 14",
            "[grey]Hidden   Sneak Attack 1d6   Expertise: Stealth[/]",
            string.Empty,
            "[grey]Party 3 of 6 active — open roster slots[/]",
        };
        return new Panel(string.Join('\n', lines))
        {
            Header = new PanelHeader(title),
            Border = this.variant == 1 ? BoxBorder.Double : BoxBorder.Rounded,
        };
    }

    private static Panel GoldBoxParty()
    {
        var table = new Table().Expand();
        table.AddColumn("[bold]ARIA[/]\nFighter 1");
        table.AddColumn("[bold]ELARA[/]\nWizard 1");
        table.AddColumn("[bold]BORIN[/]\nRogue 1");
        table.AddRow(
            "HP [green]24[/]/28  AC 17\nInsp [green]●[/]  Hit Dice 0/1\nSecond Wind 1/2",
            "HP [green]16[/]/16  AC 12\nSlots [green]● ●[/]\nConcentration —",
            "HP [green]21[/]/21  AC 14\nInsp [green]●[/]  Sneak 1d6\nExpertise 2");
        return new Panel(table)
        {
            Header = new PanelHeader("PARTY STRIP — CLASSIC GOLD BOX"),
            Border = BoxBorder.Double,
        };
    }

    private static Panel CompactPartyPanel()
    {
        var lines = new[]
        {
            "[yellow]Aria[/]   Fighter 1   HP [green]24[/]/28   AC 17   Action [green]●[/]  Bonus [green]●[/]   Second Wind 1/2",
            "[cyan]Elara[/]  Wizard 1    HP [green]16[/]/16   AC 12   Slots [green]● ●[/]   Concentration: Detect Magic",
            "[magenta]Borin[/]  Rogue 1     HP [green]21[/]/21   AC 14   Sneak Attack 1d6   Expertise: Stealth",
            "[grey]Party 3 of 6 active — open roster slots available[/]",
        };
        return new Panel(string.Join('\n', lines))
        {
            Header = new PanelHeader("PARTY"),
            Border = BoxBorder.Rounded,
        };
    }

    private static Panel InitiativePanel()
    {
        var table = new Table().Expand();
        table.AddColumn("Order");
        table.AddColumn("Combatant");
        table.AddColumn("Initiative");
        table.AddColumn("HP");
        table.AddColumn("Status");
        table.AddRow("[bold yellow]▶ 1[/]", "[yellow]Aria[/] (you)", "19", "24/28", "Action ready");
        table.AddRow("2", "[red]Goblin Scout[/]", "16", "7/12", "Targeted");
        table.AddRow("3", "[cyan]Elara[/]", "14", "16/16", "Concentrating");
        table.AddRow("4", "[red]Goblin Boss[/]", "11", "21/21", "—");
        return new Panel(table)
        {
            Header = new PanelHeader("INITIATIVE TRACKER — ROUND 2"),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Yellow),
        };
    }

    private static Panel LogPanel(int maxLines, string title)
    {
        var lines = new[]
        {
            "[grey]00:02:17[/] [yellow]◆[/] Exploration: Collapsed Watchtower entered.",
            "[grey]00:02:18[/] [cyan]◆[/] Aria notices a Goblin Scout hiding behind a crumbling pillar.",
            "[grey]00:02:18[/] [red]◆[/] Combat started! Initiative rolled (Aria 19, Goblin Scout 16, Elara 14, Goblin Boss 11).",
            "[grey]00:02:19[/] [red]◆[/] Aria hits Goblin Scout with Longsword for 8 slashing damage.",
            "[grey]00:02:19[/] [yellow]◆[/] Goblin Scout is Bloodied. [grey](7/12 HP)[/]",
            "[grey]00:02:19[/] [blue]◆[/] Elara casts Detect Magic (Concentration).",
            "[grey]00:02:19[/] [grey]◆[/] torch flickers; shadows lengthen along the east wall.",
        };
        return new Panel(string.Join('\n', lines.Take(maxLines)))
        {
            Header = new PanelHeader(title),
            Border = BoxBorder.Rounded,
        };
    }

    private Panel ModePanel()
    {
        if (this.combat)
        {
            return new Panel("[bold yellow]ACTIVE COMBATANT[/]\n[bold]Aria[/] — Fighter 1\nHP [green]24[/]/28   AC 17\nAction [green]●[/]  Bonus [green]●[/]  Reaction [green]●[/]\nMove [green]25[/]/30 ft\n\n[bold]TARGET[/]\n[red]Goblin Scout[/]  HP 7/12\nAC 13  Distance 25 ft  Cover none\n\n[bold]ACTIONS[/]\n[[1]] Longsword Attack\n[[2]] Second Wind (1/2)\n[[3]] Move\n[[4]] Cast Spell\n[[5]] End Turn")
            {
                Border = BoxBorder.Rounded,
                BorderStyle = new Style(Color.Yellow),
            };
        }

        return new Panel("[bold yellow]CONTEXTUAL ACTIONS[/]\nSelected: [yellow]Aria[/] (Fighter 1)\n\n[[1]] Move (25/30 ft left)\n[[2]] Search room\n[[3]] Interact: Chest\n[[4]] Rest\n[[5]] Inventory\n[[6]] Character sheet\n[[7]] Cast spell\n\n[bold]SCENE QUICK LOOK[/]\nExits: north, east\nLight: Bright (torch)\nHidden features: [grey]?[/]")
        {
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(Color.Grey),
        };
    }

    private static string Markup(string markup) => markup;
}
