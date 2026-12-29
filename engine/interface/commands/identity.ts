/** Personal identity, separate from the profile.* commands that configure sessions. */
import { isProfilePhoto } from '../../core/profilePhoto.ts';
import { isAvatarId, isDisplayName, suggestIdentity, type LearnerIdentity } from '../../core/identity.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalText, readString } from '../requests.ts';

export function createIdentityCommands(context: EngineContext): CommandTable {
  let illustrations: Record<string, string> | undefined;

  function present(identity: LearnerIdentity) {
    const { name, avatarId, photo } = identity;
    // Decode the small offline atlas only once. No study or statistics response embeds the artwork.
    illustrations ??= context.readContentFile<Record<string, string>>('avatars.json');
    return { name, avatarId, illustration: illustrations[avatarId], photo: photo ?? null };
  }

  function current(): LearnerIdentity {
    const identity = context.requireLearner().identity;
    if (!identity) throw new EngineFailure('not-open', 'Open the learner first.');
    return identity;
  }

  return {
    'identity.get': () => present(current()),
    'identity.suggest': request => {
      const previous = readOptionalText(request, 'previousName') || current().name;
      return present(suggestIdentity(context.now, previous));
    },
    'identity.save': request => {
      const previous = current();
      const edited = applyEdits(previous, request);
      const result = present(edited);
      if (edited !== previous) context.undoIdentity = context.requireLearner().saveIdentity(edited);
      return result;
    },
    'identity.rollback': () => {
      const undo = context.undoIdentity;
      context.undoIdentity = undefined;
      undo?.();
      return { rolledBack: Boolean(undo) };
    },
  };
}

/** Name and illustration travel together. A photo temporarily covers the illustration, never replaces it. */
function applyEdits(previous: LearnerIdentity, request: EngineRequest): LearnerIdentity {
  // A folder sync can land while the editor is open. Only replace fields the learner touched.
  const name = request.name === undefined ? previous.name : readString(request, 'name').trim();
  if (!isDisplayName(name)) throw new EngineFailure('invalid-request', 'Choose a name of 1 to 80 characters.');
  const avatarId = request.avatarId === undefined ? previous.avatarId : request.avatarId;
  if (!isAvatarId(avatarId)) throw new EngineFailure('invalid-request', 'Choose a built-in avatar.');

  let edited = previous;
  if (name !== previous.name || avatarId !== previous.avatarId) {
    const editedAt = Math.max(request.now, (previous.editedAt ?? -1) + 1);
    edited = { ...previous, name, avatarId, editedAt };
  }

  if (request.photo !== undefined && request.photo !== (previous.photo ?? null)) {
    if (request.photo !== null && !isProfilePhoto(request.photo)) {
      throw new EngineFailure('invalid-request', 'Choose a smaller JPEG photo.');
    }
    const photoEditedAt = Math.max(request.now, (previous.photoEditedAt ?? -1) + 1);
    edited = { ...edited, photoEditedAt };
    if (request.photo) edited.photo = request.photo;
    else delete edited.photo;
  }
  return edited;
}
