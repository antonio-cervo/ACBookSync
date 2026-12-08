// Orchestratore del first-sync: gira interamente nel service worker di background (mai
// nella pagina opzioni, che si limita a inviare il messaggio e può chiudersi senza
// interrompere nulla). Le 3 scelte utente: (a) merge con dedup, (b) sovrascrivi locale
// con server, (c) carica locale sul server.
import browser from "webextension-polyfill";
import { logger } from "../shared/logger";
import { emptyNodeChangeDto, type NodeChangeDto, type NodeType } from "../shared/types";
import { pushChanges } from "../shared/apiClient";
import { fetchAllChangesSince } from "../sync/pullService";
import { applyChangeToNativeTree } from "../sync/bookmarkApplier";
import { foldChangelogToSnapshot, type LiveNode } from "../sync/changelogFold";
import { suppress } from "../background/suppressionSet";
import { ensureRootMappingsRegistered } from "../rootMapping/rootMapper";
import { getConfig, updateConfig } from "../storage/configStore";
import { advanceCursor } from "../storage/cursorStore";
import {
  getMappingByNativeId,
  getNativeIdByGuid,
  removeMappingSubtree,
  setMapping,
  type MappingEntry,
} from "../storage/mappingStore";
import { releaseSyncLock, tryAcquireSyncLock } from "../storage/syncLock";
import { getFirstSyncState, setFirstSyncState, type FirstSyncChoice } from "../storage/firstSyncStateStore";
import { matchBookmark, matchFolder } from "./dedupMatcher";
import { readLocalTree, type LocalNode } from "./localTreeReader";
import { t } from "../shared/i18n";

export type { FirstSyncChoice } from "../storage/firstSyncStateStore";

export async function startFirstSync(choice: FirstSyncChoice): Promise<void> {
  // Riseguire il first-sync su un profilo già sincronizzato è un'operazione manuale voluta
  // dall'utente (es. ripristino/riconfigurazione), non più bloccata qui: la pagina opzioni
  // richiede già una conferma esplicita separata quando firstSyncCompleted è true (vedi
  // options.ts/optionsView.ts, avviso "già sincronizzato"). "merge" e "carica" sono comunque
  // idempotenti per i nodi già mappati (vedi uploadChildren/mergeChildren); "sovrascrivi"
  // cancella deliberatamente l'albero locale, da cui il suo avviso dedicato.
  const acquired = await tryAcquireSyncLock();
  if (!acquired) {
    logger.warn("Impossibile avviare il first-sync: un ciclo di sync è già in corso");
    return;
  }

  await setFirstSyncState({ status: "running", choice, startedAt: Date.now(), lastError: null });

  try {
    const config = await getConfig();
    if (!config.serverUrl || !config.token) {
      throw new Error(t("errNotConfigured"));
    }

    await ensureRootMappingsRegistered();

    const { changes, newCursor } = await fetchAllChangesSince(config.serverUrl, config.token, 0);
    const serverSnapshot = foldChangelogToSnapshot(changes);

    if (choice === "merge") {
      await mergeAllRoots(serverSnapshot, config.serverUrl, config.token);
    } else if (choice === "overwrite-local") {
      await overwriteLocalWithServer(serverSnapshot);
    } else {
      await uploadAllLocalRoots(config.serverUrl, config.token);
    }

    await advanceCursor(newCursor);
    await updateConfig({
      firstSyncCompleted: true,
      consecutiveFailures: 0,
      lastSync: { timestamp: Date.now(), outcome: "success", errorMessage: null },
    });
    await setFirstSyncState({ status: "completed", choice, startedAt: null, lastError: null });
  } catch (error) {
    const message = error instanceof Error ? error.message : String(error);
    logger.error("First-sync fallito", message);
    await updateConfig({ lastSync: { timestamp: Date.now(), outcome: "error", errorMessage: message } });
    await setFirstSyncState({ status: "failed", choice, startedAt: null, lastError: message });
  } finally {
    await releaseSyncLock();
  }
}

export { getFirstSyncState };

/**
 * Carica in blocco i figli di un parentGuid già noto: un'unica POST per livello, non per nodo.
 * Idempotente: un nodo già mappato (sincronizzato in un run precedente) non viene ricreato,
 * si ricorre solo sui suoi figli — così anche una riesecuzione accidentale del first-sync
 * non duplica ciò che è già sul server.
 */
async function uploadChildren(
  children: readonly LocalNode[],
  parentGuid: string,
  serverUrl: string,
  token: string,
): Promise<void> {
  if (children.length === 0) {
    return;
  }

  const toCreate: LocalNode[] = [];

  for (const child of children) {
    const existing = await getMappingByNativeId(child.nativeId);
    if (existing) {
      logger.warn(`Nodo già sincronizzato in precedenza (${child.title}): non ricreato, ricorro solo sui figli`);
      await uploadChildren(child.children, existing.guid, serverUrl, token);
    } else {
      toCreate.push(child);
    }
  }

  if (toCreate.length === 0) {
    return;
  }

  const dtos: NodeChangeDto[] = toCreate.map((child) => ({
    ...emptyNodeChangeDto("Create"),
    clientChangeId: crypto.randomUUID(),
    clientProvisionalId: child.nativeId,
    parentGuid,
    nodeType: (child.url ? "Bookmark" : "Folder") as NodeType,
    title: child.title,
    url: child.url ?? null,
  }));

  const response = await pushChanges(serverUrl, token, dtos);
  await advanceCursor(response.newCursor);

  for (let i = 0; i < response.acks.length; i++) {
    const ack = response.acks[i];
    const child = toCreate[i];
    if (!ack || !child) {
      continue;
    }

    if (ack.status === "Rejected" || !ack.assignedGuid) {
      logger.warn(`First-sync upload: nodo scartato (${child.title}): ${ack.rejectReason ?? "ack mancante"}`);
      continue;
    }

    const entry: MappingEntry = {
      guid: ack.assignedGuid,
      nodeType: child.url ? "Bookmark" : "Folder",
      isRoot: false,
      lastKnownParentGuid: parentGuid,
      lastKnownPosition: 0,
      lastKnownTitle: child.title,
      lastKnownUrl: child.url ?? null,
    };
    await setMapping(child.nativeId, entry);

    await uploadChildren(child.children, ack.assignedGuid, serverUrl, token);
  }
}

async function uploadAllLocalRoots(serverUrl: string, token: string): Promise<void> {
  const localRoots = await readLocalTree();
  for (const root of localRoots) {
    const rootEntry = await getMappingByNativeId(root.nativeId);
    if (!rootEntry) {
      continue;
    }
    await uploadChildren(root.children, rootEntry.guid, serverUrl, token);
  }
}

function childrenOf(parentGuid: string, serverSnapshot: ReadonlyMap<string, LiveNode>): LiveNode[] {
  return [...serverSnapshot.values()].filter((node) => node.parentGuid === parentGuid);
}

async function createServerSubtreeLocally(serverNode: LiveNode, serverSnapshot: ReadonlyMap<string, LiveNode>): Promise<void> {
  const createDto: NodeChangeDto = {
    ...emptyNodeChangeDto("Create"),
    clientChangeId: crypto.randomUUID(),
    nodeGuid: serverNode.guid,
    parentGuid: serverNode.parentGuid,
    nodeType: serverNode.nodeType,
    title: serverNode.title,
    url: serverNode.url,
    position: serverNode.position,
  };

  await applyChangeToNativeTree(createDto);

  if (serverNode.nodeType === "Folder") {
    for (const child of childrenOf(serverNode.guid, serverSnapshot)) {
      await createServerSubtreeLocally(child, serverSnapshot);
    }
  }
}

async function mergeChildren(
  localChildren: readonly LocalNode[],
  parentGuid: string,
  serverSnapshot: ReadonlyMap<string, LiveNode>,
  serverUrl: string,
  token: string,
): Promise<void> {
  const serverSiblings = childrenOf(parentGuid, serverSnapshot);
  const matchedServerGuids = new Set<string>();
  const localOnly: LocalNode[] = [];

  for (const local of localChildren) {
    const isFolder = !local.url;
    // Un nodo del server già abbinato non è più disponibile: con due preferiti locali
    // uguali (stesso titolo e url) entrambi finivano sullo stesso guid, e cancellarne uno
    // cancellava anche l'altro. Il secondo ora resta solo-locale e viene caricato.
    const available = serverSiblings.filter((sibling) => !matchedServerGuids.has(sibling.guid));
    const match = isFolder
      ? matchFolder({ title: local.title }, available)
      : matchBookmark({ title: local.title, url: local.url }, available);

    if (!match) {
      localOnly.push(local);
      continue;
    }

    matchedServerGuids.add(match.guid);
    await setMapping(local.nativeId, {
      guid: match.guid,
      nodeType: match.nodeType,
      isRoot: false,
      lastKnownParentGuid: parentGuid,
      lastKnownPosition: match.position,
      lastKnownTitle: match.title,
      lastKnownUrl: match.url,
    });

    if (isFolder) {
      await mergeChildren(local.children, match.guid, serverSnapshot, serverUrl, token);
    }
  }

  // Nodi presenti solo in locale: caricali sul server (ricorre automaticamente sui loro figli).
  await uploadChildren(localOnly, parentGuid, serverUrl, token);

  // Nodi presenti solo sul server: crearli in locale.
  const parentNativeId = await getNativeIdByGuid(parentGuid);
  if (parentNativeId) {
    for (const serverChild of serverSiblings) {
      if (!matchedServerGuids.has(serverChild.guid)) {
        await createServerSubtreeLocally(serverChild, serverSnapshot);
      }
    }
  }
}

async function mergeAllRoots(serverSnapshot: ReadonlyMap<string, LiveNode>, serverUrl: string, token: string): Promise<void> {
  const localRoots = await readLocalTree();
  for (const root of localRoots) {
    const rootEntry = await getMappingByNativeId(root.nativeId);
    if (!rootEntry) {
      continue;
    }
    await mergeChildren(root.children, rootEntry.guid, serverSnapshot, serverUrl, token);
  }
}

async function overwriteLocalWithServer(serverSnapshot: ReadonlyMap<string, LiveNode>): Promise<void> {
  const localRoots = await readLocalTree();

  for (const root of localRoots) {
    const rootEntry = await getMappingByNativeId(root.nativeId);
    if (!rootEntry) {
      continue;
    }

    for (const child of root.children) {
      suppress(child.nativeId);
      await browser.bookmarks.removeTree(child.nativeId);
      await removeMappingSubtree(child.nativeId);
    }

    for (const serverChild of childrenOf(rootEntry.guid, serverSnapshot)) {
      await createServerSubtreeLocally(serverChild, serverSnapshot);
    }
  }
}
