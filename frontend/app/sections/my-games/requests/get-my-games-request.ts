import { request, type GameSummary } from "~/lib/api";

export const getMyGamesRequest = () => request<GameSummary[]>("/games");
