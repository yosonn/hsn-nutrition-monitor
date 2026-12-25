'use strict';

function createVisionQueue() {
  const pending = [];
  let active = false;

  async function processPending() {
    if (active) return;
    active = true;
    while (pending.length) {
      const task = pending.shift();
      task.signal?.removeEventListener('abort', task.cancel);
      try {
        task.signal?.throwIfAborted();
        task.resolve(await task.work());
      } catch (error) {
        task.reject(error);
      }
    }
    active = false;
  }

  return (work, signal) => new Promise((resolve, reject) => {
    signal?.throwIfAborted();
    const task = { work, signal, resolve, reject, cancel };
    function cancel() {
      const index = pending.indexOf(task);
      if (index !== -1) pending.splice(index, 1);
      reject(signal.reason);
    }
    pending.push(task);
    signal?.addEventListener('abort', cancel, { once: true });
    void processPending();
  });
}

module.exports = { createVisionQueue };
