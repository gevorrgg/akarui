/**
 * The entry point of akarui-engine.js, the bundle every native app loads into its JavaScript engine.
 * It defines one global:
 *
 *   const engine = AkaruiEngine.create({ readContent(fileName) { … }, readReviews() { … } });
 *   const responseJson = engine.handle(requestJson);
 */
import { Engine } from './Engine.ts';
import { PROTOCOL_VERSION, type EngineHost } from './protocol.ts';

interface EngineHandle {
  handle(requestJson: string): string;
}

const AkaruiEngine = {
  protocolVersion: PROTOCOL_VERSION,

  create(host: EngineHost): EngineHandle {
    const engine = new Engine(host);

    return { handle: requestJson => engine.handle(requestJson) };
  },
};

(globalThis as { AkaruiEngine?: typeof AkaruiEngine }).AkaruiEngine = AkaruiEngine;
