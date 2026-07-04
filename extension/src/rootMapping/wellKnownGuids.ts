// Guid fissi delle 3 radici canoniche, IDENTICI a server/ACBookSync.Core/Data/WellKnownGuids.cs.
// Non arrivano mai via changelog: sono un accordo fuori banda tra server e client.

export const WELL_KNOWN_GUIDS = {
  toolbar: "00000000-0000-0000-0000-000000000001",
  other: "00000000-0000-0000-0000-000000000002",
  mobile: "00000000-0000-0000-0000-000000000003",
} as const;

export type CanonicalRoot = keyof typeof WELL_KNOWN_GUIDS;
