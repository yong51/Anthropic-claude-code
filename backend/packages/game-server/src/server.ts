import { WebSocket, WebSocketServer } from 'ws';
import { PlayerId } from '@estimation/card-engine';
import { ClientMessage, ServerMessage } from './protocol';
import { TableSession, TableSessionError } from './tableSession';
import { BiddingError, IllegalPlayError } from '@estimation/card-engine';

interface TableConnections {
  session: TableSession | null;
  sockets: Map<PlayerId, WebSocket>;
  pendingSeatOrder: PlayerId[];
}

/**
 * Thin WebSocket transport layer. All actual game logic lives in
 * TableSession — this file's only job is: parse incoming JSON, route it
 * to the right table's session, and fan the resulting emit() calls back
 * out to the correct socket(s).
 */
export class GameServer {
  private readonly tables = new Map<string, TableConnections>();
  private readonly wss: WebSocketServer;

  constructor(port: number) {
    this.wss = new WebSocketServer({ port });
    this.wss.on('connection', (socket) => this.handleConnection(socket));
  }

  private handleConnection(socket: WebSocket): void {
    socket.on('message', (raw) => {
      let message: ClientMessage;
      try {
        message = JSON.parse(raw.toString());
      } catch {
        this.sendError(socket, 'Malformed message: not valid JSON');
        return;
      }
      this.handleMessage(socket, message);
    });
  }

  private handleMessage(socket: WebSocket, message: ClientMessage): void {
    try {
      switch (message.type) {
        case 'join_table':
          this.handleJoin(socket, message.tableId, message.playerId);
          return;
        case 'dash_call_response': {
          const table = this.requireTable(message.tableId);
          table.session.submitDashCall(message.playerId, message.wantsDashCall, message.variant);
          return;
        }
        case 'place_bid': {
          const table = this.requireTable(message.tableId);
          table.session.submitBidAction(message.playerId, {
            type: 'bid',
            tricks: message.tricks,
            trump: message.trump,
          });
          return;
        }
        case 'pass_bid': {
          const table = this.requireTable(message.tableId);
          table.session.submitBidAction(message.playerId, { type: 'pass' });
          return;
        }
        case 'play_card': {
          const table = this.requireTable(message.tableId);
          table.session.submitCardPlay(message.playerId, message.card);
          return;
        }
      }
    } catch (err) {
      if (err instanceof TableSessionError || err instanceof BiddingError || err instanceof IllegalPlayError) {
        this.sendError(socket, err.message);
      } else {
        this.sendError(socket, 'Internal server error');
        // eslint-disable-next-line no-console
        console.error('Unexpected error handling message', message, err instanceof Error ? err.message : err);
      }
    }
  }

  /**
   * Creates the table (with a fixed 4-seat order derived from join order)
   * the first time any player joins, and registers this socket against
   * that player's seat. Starts the round automatically once all 4 seats
   * are filled.
   *
   * NOTE: production matchmaking (Firebase-backed queue, per the GDD)
   * decides WHO gets seated at a table before this point — this method
   * just wires up the already-decided 4 players' sockets.
   */
  private handleJoin(socket: WebSocket, tableId: string, playerId: PlayerId): void {
    let table = this.tables.get(tableId);

    if (!table) {
      // First join for this table — caller is expected to join all 4
      // players in sequence for this simple reference implementation.
      table = { session: null, sockets: new Map(), pendingSeatOrder: [] };
      this.tables.set(tableId, table);
    }

    table.pendingSeatOrder.push(playerId);
    table.sockets.set(playerId, socket);

    if (table.pendingSeatOrder.length === 4) {
      const emit = (target: PlayerId | 'all', msg: ServerMessage) => this.broadcast(tableId, target, msg);
      table.session = new TableSession(tableId, table.pendingSeatOrder, emit);
      this.broadcast(tableId, 'all', {
        type: 'table_joined',
        tableId,
        playerId,
        seatOrder: table.pendingSeatOrder,
      });
      table.session.startRound();
    }
  }

  private requireTable(tableId: string): { session: TableSession } {
    const table = this.tables.get(tableId);
    if (!table || !table.session) {
      throw new TableSessionError(`Table ${tableId} is not ready (not all 4 seats joined yet)`);
    }
    return { session: table.session };
  }

  private broadcast(tableId: string, target: PlayerId | 'all', message: ServerMessage): void {
    const table = this.tables.get(tableId);
    if (!table) return;

    if (target === 'all') {
      for (const socket of table.sockets.values()) {
        if (socket.readyState === socket.OPEN) socket.send(JSON.stringify(message));
      }
    } else {
      const socket = table.sockets.get(target);
      if (socket && socket.readyState === socket.OPEN) socket.send(JSON.stringify(message));
    }
  }

  private sendError(socket: WebSocket, message: string): void {
    const errorMessage: ServerMessage = { type: 'error', message };
    if (socket.readyState === socket.OPEN) socket.send(JSON.stringify(errorMessage));
  }

  close(): void {
    this.wss.close();
  }
}
