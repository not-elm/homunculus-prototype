import type { SidebarsConfig } from "@docusaurus/plugin-content-docs";

const sidebars: SidebarsConfig = {
  docs: [
    "intro",
    {
      type: "category",
      label: "Autonomy",
      collapsed: false,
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
      items: ["architecture/modules", "architecture/ai-connection", "architecture/data"],
    },
    "extending/mods",
  ],
};

export default sidebars;
