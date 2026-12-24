import type {SidebarsConfig} from '@docusaurus/plugin-content-docs';

const sidebars: SidebarsConfig = {
  portalSidebar: [
    'intro',
    {
      type: 'category',
      label: 'End-User & Field Guide',
      collapsed: false,
      items: [
        'user-guide/quick-start',
        'user-guide/operational-workflows',
        'user-guide/troubleshooting',
      ],
    },
    {
      type: 'category',
      label: 'Developer & Architecture Guide',
      collapsed: false,
      items: [
        'developer-guide/architecture',
        'developer-guide/protocol-and-security',
        'developer-guide/testing-and-extending',
      ],
    },
  ],
};

export default sidebars;