using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Core.Simulation;
using UnityEngine;

namespace Core.Presentation
{
    public sealed class SaveLoadController : MonoBehaviour
    {
        public SimBridge Bridge;
        public string SaveFileName = "village1_snapshot.save.gz";

        private SnapshotBuffer _saveBuffer;
        private SnapshotBuffer _loadBuffer;

        private int _busyFlag;
        private int _activeOp; // 0=none, 1=save, 2=load
        private Task _activeSaveTask;
        private Task<SnapshotLoadResult> _activeLoadTask;
        private string _lastError;

        public bool IsBusy
        {
            get { return Volatile.Read(ref _busyFlag) != 0; }
        }

        public string LastError
        {
            get { return _lastError; }
        }

        public string DefaultSavePath
        {
            get
            {
                string file = string.IsNullOrEmpty(SaveFileName) ? "village1_snapshot.save.gz" : SaveFileName;
                return Path.Combine(Application.persistentDataPath, file);
            }
        }

        private void Awake()
        {
            if (Bridge == null)
            {
                Bridge = SimBridge.Instance;
            }
        }

        public void RequestSaveAsync(string path = null)
        {
            SimBridge bridge = Bridge != null ? Bridge : SimBridge.Instance;
            if (bridge == null || !bridge.IsInitialized)
            {
                PublishFailure(bridge, 1, "SimBridge is not initialized.");
                return;
            }

            if (Interlocked.CompareExchange(ref _busyFlag, 1, 0) != 0)
            {
                return;
            }

            string targetPath = string.IsNullOrEmpty(path) ? DefaultSavePath : path;
            try
            {
                if (_saveBuffer == null)
                {
                    _saveBuffer = new SnapshotBuffer(bridge.World);
                }

                // Main-thread contiguous capture (< 1 ms, 0 GC steady-state).
                bridge.CaptureSnapshot(_saveBuffer);

                _activeOp = 1;
                _lastError = null;
                _activeSaveTask = SnapshotStore.SaveAsync(targetPath, _saveBuffer);
            }
            catch (Exception ex)
            {
                _activeOp = 0;
                _activeSaveTask = null;
                _lastError = ex.Message;
                Volatile.Write(ref _busyFlag, 0);
                PublishFailure(bridge, 1, ex.Message);
            }
        }

        public void RequestLoadAsync(string path = null)
        {
            SimBridge bridge = Bridge != null ? Bridge : SimBridge.Instance;
            if (bridge == null || !bridge.IsInitialized)
            {
                PublishFailure(bridge, 2, "SimBridge is not initialized.");
                return;
            }

            if (Interlocked.CompareExchange(ref _busyFlag, 1, 0) != 0)
            {
                return;
            }

            string targetPath = string.IsNullOrEmpty(path) ? DefaultSavePath : path;
            try
            {
                if (_loadBuffer == null)
                {
                    _loadBuffer = new SnapshotBuffer(bridge.World);
                }

                _activeOp = 2;
                _lastError = null;
                _activeLoadTask = SnapshotStore.LoadBufferAsync(targetPath, _loadBuffer);
            }
            catch (Exception ex)
            {
                _activeOp = 0;
                _activeLoadTask = null;
                _lastError = ex.Message;
                Volatile.Write(ref _busyFlag, 0);
                PublishFailure(bridge, 2, ex.Message);
            }
        }

        private void Update()
        {
            if (_activeOp == 0)
            {
                return;
            }

            SimBridge bridge = Bridge != null ? Bridge : SimBridge.Instance;
            if (_activeOp == 1 && _activeSaveTask != null && _activeSaveTask.IsCompleted)
            {
                Task t = _activeSaveTask;
                _activeSaveTask = null;
                _activeOp = 0;

                if (t.IsFaulted)
                {
                    string err = t.Exception != null && t.Exception.InnerException != null
                        ? t.Exception.InnerException.Message
                        : (t.Exception != null ? t.Exception.Message : "Unknown save error.");
                    _lastError = err;
                    Volatile.Write(ref _busyFlag, 0);
                    PublishFailure(bridge, 1, err);
                }
                else
                {
                    Volatile.Write(ref _busyFlag, 0);
                    if (bridge != null)
                    {
                        long tick = bridge.World != null ? bridge.World.Clock.Tick : 0L;
                        int bytes = _saveBuffer != null ? _saveBuffer.RawBytes : 0;
                        PresentationEvent evt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.SaveCompleted,
                            ActorCharIdx = -1,
                            TargetCharIdx = -1,
                            AuxInt = bytes,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = tick
                        };
                        bridge.Bus.Publish(in evt);
                    }
                }
            }
            else if (_activeOp == 2 && _activeLoadTask != null && _activeLoadTask.IsCompleted)
            {
                Task<SnapshotLoadResult> t = _activeLoadTask;
                _activeLoadTask = null;
                _activeOp = 0;

                if (t.IsFaulted)
                {
                    string err = t.Exception != null && t.Exception.InnerException != null
                        ? t.Exception.InnerException.Message
                        : (t.Exception != null ? t.Exception.Message : "Unknown load error.");
                    _lastError = err;
                    Volatile.Write(ref _busyFlag, 0);
                    PublishFailure(bridge, 2, err);
                }
                else
                {
                    SnapshotLoadResult res = t.Result;
                    if (!res.Success)
                    {
                        _lastError = res.Error;
                        Volatile.Write(ref _busyFlag, 0);
                        PublishFailure(bridge, 2, res.Error);
                    }
                    else if (bridge != null)
                    {
                        bridge.ApplySnapshot(_loadBuffer);
                        Volatile.Write(ref _busyFlag, 0);

                        long tick = bridge.World != null ? bridge.World.Clock.Tick : 0L;
                        PresentationEvent loadEvt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.LoadCompleted,
                            ActorCharIdx = -1,
                            TargetCharIdx = -1,
                            AuxInt = _loadBuffer != null ? _loadBuffer.RawBytes : 0,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = tick
                        };
                        bridge.Bus.Publish(in loadEvt);

                        PresentationEvent adaptEvt = new PresentationEvent
                        {
                            Kind = PresentationEventKind.BreachAdapted,
                            ActorCharIdx = (int)bridge.LastDefeatDestination,
                            TargetCharIdx = -1,
                            AuxInt = -1,
                            Value = 0f,
                            WorldPos = Vector3.zero,
                            SimTick = tick
                        };
                        bridge.Bus.Publish(in adaptEvt);
                    }
                    else
                    {
                        Volatile.Write(ref _busyFlag, 0);
                    }
                }
            }
        }

        private static void PublishFailure(SimBridge bridge, int opKind, string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogWarning("[SaveLoadController] " + (opKind == 1 ? "Save" : "Load") + " failed: " + error);
            }
            if (bridge != null)
            {
                long tick = bridge.World != null ? bridge.World.Clock.Tick : 0L;
                PresentationEvent evt = new PresentationEvent
                {
                    Kind = PresentationEventKind.SaveLoadFailed,
                    ActorCharIdx = opKind,
                    TargetCharIdx = -1,
                    AuxInt = opKind,
                    Value = 0f,
                    WorldPos = Vector3.zero,
                    SimTick = tick
                };
                bridge.Bus.Publish(in evt);
            }
        }
    }
}
