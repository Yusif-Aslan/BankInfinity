export interface ApiProblemDetails {
  status: number;
  /** machine-readable error code, e.g. "transfer.insufficient_funds" */
  title: string;
  detail: string;
  /** present only on validation failures — field name -> messages */
  errors?: Record<string, string[]>;
}
