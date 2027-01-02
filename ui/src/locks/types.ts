/** What a tablet of the game master knows of the two codes. */
export interface LocksState {
  tableCode: boolean;
  privateCode: boolean;
  /** This tablet sees the private content for now. */
  privateOpen: boolean;
}
