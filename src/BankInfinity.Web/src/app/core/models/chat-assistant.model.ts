export interface ChatMessageDto {
  role: 'user' | 'assistant';
  content: string;
}

// question: max 1000 chars. history: max 10 messages, each content max 2000 chars.
export interface AskAssistantRequest {
  question: string;
  history: ChatMessageDto[];
}

export interface AssistantReplyDto {
  reply: string;
  isFallback: boolean;
  respondedAtUtc: string;
}
