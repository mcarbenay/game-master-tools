export interface TableStatus {
  /** null: nothing is being played. A null campaign plays the sounds of the table alone. */
  active: { campaignId: string | null; sessionId: string | null } | null;
  campaigns: InstalledCampaign[];
  installing: { name: string | null; received: number; unpacking: boolean } | null;
  workshop: string | null;
}

export interface InstalledCampaign {
  id: string;
  name: string;
  game: string;
  exportedAt: string;
  sessions: { id: string; name: string }[];
  lastSessionId: string | null;
}

export interface WorkshopCampaign {
  id: string;
  name: string;
  game: string;
}

export interface InstallResult {
  id: string;
  name: string;
  missing: number;
}

const games: Record<string, string> = {
  'ars-magica': 'Ars Magica',
  cthulhu: "L'Appel de Cthulhu",
  shadowrun: 'Shadowrun',
};

export const gameName = (game: string) => games[game] ?? 'Autre jeu';
