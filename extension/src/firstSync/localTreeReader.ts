// Legge l'albero nativo dei preferiti del browser e lo appiattisce in una struttura
// LocalNode ricorsiva, esclusa la radice nativa "0". Le 3 radici canoniche (toolbar/
// other/mobile) compaiono come primo livello di questo albero.
import browser, { type Bookmarks } from "webextension-polyfill";

export interface LocalNode {
  nativeId: string;
  parentNativeId: string | null;
  title: string;
  url?: string;
  children: LocalNode[];
}

function toLocalNode(node: Bookmarks.BookmarkTreeNode, parentNativeId: string | null): LocalNode {
  return {
    nativeId: node.id,
    parentNativeId,
    title: node.title,
    url: node.url,
    children: (node.children ?? []).map((child) => toLocalNode(child, node.id)),
  };
}

export async function readLocalTree(): Promise<LocalNode[]> {
  const tree = await browser.bookmarks.getTree();
  const topLevel = tree[0]?.children ?? [];
  return topLevel.map((child) => toLocalNode(child, null));
}
