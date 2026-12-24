import {themes as prismThemes} from 'prism-react-renderer';
import type {Config} from '@docusaurus/types';
import type * as Preset from '@docusaurus/preset-classic';

const githubRepo = process.env.GITHUB_REPOSITORY || 'local/OnvifEventValidator';
const [repoOwner, repoName] = githubRepo.split('/');
const isGitHubActions = process.env.GITHUB_ACTIONS === 'true';

const siteUrl = isGitHubActions
  ? `https://${repoOwner.toLowerCase()}.github.io`
  : 'http://localhost:3000';

const baseUrl = isGitHubActions ? `/${repoName}/` : '/';
const repoUrl = `https://github.com/${repoOwner}/${repoName}`;

const config: Config = {
  title: 'ONVIF Event Validator',
  tagline: 'Zero-Trust Camera Telemetry & Avigilon Unity Conformance Auditor',
  favicon: 'img/favicon.ico',

  url: siteUrl,
  baseUrl: baseUrl,

  organizationName: repoOwner,
  projectName: repoName,
  trailingSlash: false,

  onBrokenLinks: 'throw',
  onBrokenMarkdownLinks: 'throw',

  i18n: {
    defaultLocale: 'en',
    locales: ['en'],
  },

  markdown: {
    mermaid: true,
  },
  themes: ['@docusaurus/theme-mermaid'],

  presets: [
    [
      'classic',
      {
        docs: {
          routeBasePath: '/',
          sidebarPath: './sidebars.ts',
        },
        blog: false,
        pages: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      } satisfies Preset.Options,
    ],
  ],

  themeConfig: {
    colorMode: {
      defaultMode: 'dark',
      disableSwitch: false,
      respectPrefersColorScheme: false,
    },
    navbar: {
      title: 'ONVIF Event Validator',
      logo: {
        alt: 'ONVIF Event Validator Logo',
        src: 'img/logo.png',
      },
      items: [
        {
          type: 'docSidebar',
          sidebarId: 'portalSidebar',
          position: 'left',
          label: 'Documentation',
        },
        {
          href: `${repoUrl}/releases/latest`,
          label: 'Download Portable .EXE',
          position: 'right',
        },
        {
          href: repoUrl,
          label: 'GitHub Repo',
          position: 'right',
        },
      ],
    },
    footer: {
      style: 'dark',
      links: [
        {
          title: 'Guides',
          items: [
            { label: 'Architecture & Overview', to: '/' },
            { label: 'Field Technician Quick Start', to: '/user-guide/quick-start' },
            { label: 'Developer Architecture', to: '/developer-guide/architecture' },
          ],
        },
        {
          title: 'Distribution',
          items: [
            { label: 'Latest Portable Release (v1.0.0)', href: `${repoUrl}/releases/latest` },
            { label: 'Source Repository', href: repoUrl },
          ],
        },
      ],
      copyright: `Copyright © ${new Date().getFullYear()} ONVIF Event Validator Contributors. Built with .NET 8 WPF & Docusaurus.`,
    },
    prism: {
      theme: prismThemes.github,
      darkTheme: prismThemes.dracula,
      additionalLanguages: ['csharp', 'powershell', 'xml-doc'],
    },
  } satisfies Preset.ThemeConfig,
};

export default config;