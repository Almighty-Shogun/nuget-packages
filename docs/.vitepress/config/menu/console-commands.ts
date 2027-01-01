import type { DefaultTheme } from 'vitepress'

export const consoleCommands: DefaultTheme.SidebarItem[] = [
    {
        text: 'Console Commands',
        items: [
            { text: 'Introduction', link: '/console-commands/' },
            { text: 'Installation', link: '/console-commands/installation' }
        ]
    },
    {
        text: 'Extensions',
        collapsed: false,
        items: [
            { text: 'AddConsoleCommands', link: '/console-commands/extensions/add-console-commands' },
            { text: 'RegisterConsoleCommands', link: '/console-commands/extensions/register-console-commands' }
        ]
    },
    {
        text: 'Attributes',
        collapsed: false,
        items: [
            { text: 'Alias', link: '/console-commands/attributes/alias-attribute' },
            { text: 'ConsoleCommand', link: '/console-commands/attributes/console-command-attribute' },
            { text: 'ConsoleSubCommand', link: '/console-commands/attributes/console-sub-command-attribute' },
            { text: 'Example', link: '/console-commands/attributes/example-attribute' }
        ]
    },
    {
        text: 'Services',
        collapsed: false,
        items: [
            { text: 'ConsoleCommandHandler', link: '/console-commands/services/console-command-handler' }
        ]
    },
    {
        text: 'Utilities',
        collapsed: false,
        items: [
            { text: 'ConsoleCommandDiscovery', link: '/console-commands/utilities/console-command-discovery' }
        ]
    },
    {
        text: 'Types',
        collapsed: false,
        items: [
            { text: 'ArgumentParsingMode', link: '/console-commands/types/argument-parsing-mode' },
            { text: 'ConsoleCommand', link: '/console-commands/types/console-command' },
            { text: 'ConsoleCommandBase', link: '/console-commands/types/console-command-base' },
            { text: 'ConsoleCommandErrorEvent', link: '/console-commands/types/console-command-error-event' },
            { text: 'ConsoleSubCommand', link: '/console-commands/types/console-sub-command' }
        ]
    },
];
