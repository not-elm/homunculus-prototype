import type { Options, ThemeConfig } from "@docusaurus/preset-classic";
import type { Config } from "@docusaurus/types";
import { themes } from "prism-react-renderer";

const repository = "https://github.com/not-elm/homunculus-prototype";

const config: Config = {
  title: "homunculus-prototype",
  tagline: "A prototype of a desktop character that lives on its own",
  favicon: "img/logo.svg",

  url: "https://not-elm.github.io",
  baseUrl: "/homunculus-prototype/",
  organizationName: "not-elm",
  projectName: "homunculus-prototype",
  trailingSlash: false,

  onBrokenLinks: "throw",
  onBrokenAnchors: "throw",
  markdown: {
    mermaid: true,
    hooks: {
      onBrokenMarkdownLinks: "throw",
      onBrokenMarkdownImages: "throw",
    },
  },

  i18n: {
    defaultLocale: "en",
    locales: ["en", "ja"],
    localeConfigs: {
      en: { label: "English", htmlLang: "en" },
      ja: { label: "日本語", htmlLang: "ja" },
    },
  },

  themes: [
    "@docusaurus/theme-mermaid",
    [
      "@easyops-cn/docusaurus-search-local",
      { hashed: true, indexBlog: false, docsRouteBasePath: "/", language: ["en", "ja"] },
    ],
  ],

  presets: [
    [
      "classic",
      {
        docs: {
          routeBasePath: "/",
          sidebarPath: "./sidebars.ts",
          editUrl: `${repository}/edit/main/docs/website/`,
          editLocalizedFiles: true,
        },
        blog: false,
        theme: { customCss: "./src/css/custom.css" },
      } satisfies Options,
    ],
  ],

  themeConfig: {
    colorMode: { respectPrefersColorScheme: true },
    navbar: {
      title: "homunculus-prototype",
      logo: { alt: "", src: "img/logo.svg" },
      items: [
        { type: "docSidebar", sidebarId: "docs", position: "left", label: "Docs" },
        { type: "localeDropdown", position: "right" },
        { href: repository, label: "GitHub", position: "right" },
      ],
    },
    mermaid: { options: { flowchart: { wrappingWidth: 260 } } },
    prism: {
      theme: themes.github,
      darkTheme: themes.dracula,
      additionalLanguages: ["csharp", "json", "bash"],
    },
  } satisfies ThemeConfig,
};

export default config;
