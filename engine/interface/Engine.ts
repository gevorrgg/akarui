/**
 * The learning engine as the native apps see it: one object that takes a request and gives a
 * response, both plain JSON. It owns the content library, the learner and the running session,
 * and it uses exactly the same scheduling, exercises and evaluation as the web app.
 *
 * Each group of commands lives in commands/; this file only dispatches requests to them and makes
 * sure that a failed request saves nothing.
 */
import { createCharacterCommands } from './commands/characters.ts';
import { createDeckCommands } from './commands/decks.ts';
import { createDataCommands } from './commands/data.ts';
import { createDrawingCommands } from './commands/drawing.ts';
import { createMarkCommands } from './commands/marks.ts';
import { createQuickCommands } from './commands/quickPractice.ts';
import { createHomeCommands } from './commands/home.ts';
import { createIdentityCommands } from './commands/identity.ts';
import { createReadingCommands } from './commands/reading.ts';
import { createRepeatCommands } from './commands/repeats.ts';
import { createSessionCommands } from './commands/session.ts';
import { createSettingsCommands } from './commands/settings.ts';
import { createStatisticsCommands } from './commands/statistics.ts';
import { createTextCommands } from './commands/text.ts';
import { createWidgetCommands } from './commands/widget.ts';
import { EngineContext, type CommandTable } from './EngineContext.ts';
import { EngineFailure, type EngineHost, type EngineResponse } from './protocol.ts';
import { describeError, parseRequest } from './requests.ts';

export class Engine {
  private readonly context: EngineContext;
  private readonly commands: CommandTable;

  constructor(host: EngineHost) {
    this.context = new EngineContext(host);
    this.commands = createAllCommands(this.context);
  }

  /** The one entry point. Never throws: failures come back as { ok: false }. */
  handle(requestJson: string): string {
    const response = this.handleRequest(requestJson);

    return JSON.stringify(response);
  }

  private handleRequest(requestJson: string): EngineResponse {
    const { storage } = this.context;

    try {
      const request = parseRequest(requestJson);
      if (request.command !== 'marks.rollback') this.context.undoMark = undefined;
      if (request.command !== 'identity.rollback') this.context.undoIdentity = undefined;
      const command = this.commands[request.command];

      if (!command) {
        throw new EngineFailure('unknown-command', `There is no command "${request.command}".`);
      }

      this.context.now = request.now;
      const result = command(request) ?? null;

      return { ok: true, result, changes: storage.takeChanges() };
    } catch (error) {
      // Nothing half-done may be saved, so the changes of a failed request are dropped.
      storage.takeChanges();

      return { ok: false, error: describeError(error), changes: [] };
    }
  }
}

function createAllCommands(context: EngineContext): CommandTable {
  return {
    ...createHomeCommands(context),
    ...createIdentityCommands(context),
    ...createMarkCommands(context),
    ...createQuickCommands(context),
    ...createSessionCommands(context),
    ...createDrawingCommands(context),
    ...createCharacterCommands(context),
    ...createDeckCommands(context),
    ...createRepeatCommands(context),
    ...createStatisticsCommands(context),
    ...createSettingsCommands(context),
    ...createDataCommands(context),
    ...createTextCommands(),
    ...createReadingCommands(context),
    ...createWidgetCommands(context),
  };
}
