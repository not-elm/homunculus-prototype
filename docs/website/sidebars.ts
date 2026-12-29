import type { SidebarsConfig } from "@docusaurus/plugin-content-docs";

const sidebars: SidebarsConfig = {
  docs: [
    "intro",
    "getting-started",
    {
      type: "category",
      label: "How the character lives",
      collapsed: false,
      link: { type: "doc", id: "autonomy/overview" },
      items: [
        "autonomy/planning",
        "autonomy/action",
        "autonomy/observation",
        "autonomy/memory",
        "autonomy/reflection",
        "autonomy/reaction",
        "autonomy/conversation",
      ],
    },
    {
      type: "category",
      label: "Architecture",
      collapsed: false,
      items: [
        "architecture/modules",
        "architecture/running",
        "architecture/ai-connection",
        "architecture/data",
      ],
    },
    {
      type: "category",
      label: "Extensions (MODs)",
      collapsed: false,
      items: ["extending/mods", "extending/write-an-action"],
    },
    "status",
    "open-problems",
    "contributing",
  ],
};

export default sidebars;
