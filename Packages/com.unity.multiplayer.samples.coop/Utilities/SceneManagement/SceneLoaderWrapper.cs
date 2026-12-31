using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unity.Multiplayer.Samples.Utilities
{
    public class SceneLoaderWrapper : NetworkBehaviour
    {
        /// <summary>
        /// 通过封装场景管理 API 来管理加载界面（loading screen）。它使用 SceneManager 加载场景，
        /// 或者在启用了场景管理（scene management）的监听服务器（listening server）上
        /// 使用 NetworkSceneManager 加载场景，并负责加载界面的启动与停止。
        /// </summary>

        [SerializeField]
        ClientLoadingScreen m_ClientLoadingScreen;

        [SerializeField]
        LoadingProgressManager m_LoadingProgressManager;

        bool IsNetworkSceneManagementEnabled => NetworkManager != null && NetworkManager.SceneManager != null && NetworkManager.NetworkConfig.EnableSceneManagement;

        bool m_IsInitialized;

        public static SceneLoaderWrapper Instance { get; protected set; }

        public virtual void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
            }
            else
            {
                Instance = this;
            }
            DontDestroyOnLoad(this);
        }

        public virtual void Start()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            NetworkManager.OnServerStarted += OnNetworkingSessionStarted;
            NetworkManager.OnClientStarted += OnNetworkingSessionStarted;
            NetworkManager.OnServerStopped += OnNetworkingSessionEnded;
            NetworkManager.OnClientStopped += OnNetworkingSessionEnded;
        }

        void OnNetworkingSessionStarted()
        {
            // 这样可以避免在主机（host）上被调用两次——主机同时会收到 OnServerStarted 和 OnClientStarted 回调
            if (!m_IsInitialized)
            {
                if (IsNetworkSceneManagementEnabled)
                {
                    NetworkManager.SceneManager.OnSceneEvent += OnSceneEvent;
                }

                m_IsInitialized = true;
            }
        }

        void OnNetworkingSessionEnded(bool unused)
        {
            if (m_IsInitialized)
            {
                if (IsNetworkSceneManagementEnabled)
                {
                    NetworkManager.SceneManager.OnSceneEvent -= OnSceneEvent;
                }

                m_IsInitialized = false;
            }
        }

        public override void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (NetworkManager != null)
            {
                NetworkManager.OnServerStarted -= OnNetworkingSessionStarted;
                NetworkManager.OnClientStarted -= OnNetworkingSessionStarted;
                NetworkManager.OnServerStopped -= OnNetworkingSessionEnded;
                NetworkManager.OnClientStopped -= OnNetworkingSessionEnded;
            }
            base.OnDestroy();
        }

        /// <summary>
        /// 使用指定的 loadSceneMode 异步加载场景：若当前是启用了 SceneManagement 的监听服务器，
        /// 则使用 NetworkSceneManager，否则使用 SceneManager。如果场景是通过 SceneManager 加载的，
        /// 该方法还会触发加载界面的启动。
        /// </summary>
        /// <param name="sceneName">要加载的场景的名称或路径。</param>
        /// <param name="useNetworkSceneManager">如果为 true，则使用 NetworkSceneManager，否则使用 SceneManager</param>
        /// <param name="loadSceneMode">如果为 LoadSceneMode.Single，则在加载前会卸载当前的所有场景。</param>
        public virtual void LoadScene(string sceneName, bool useNetworkSceneManager, LoadSceneMode loadSceneMode = LoadSceneMode.Single)
        {
            if (useNetworkSceneManager)
            {
                if (IsSpawned && IsNetworkSceneManagementEnabled && !NetworkManager.ShutdownInProgress)
                {
                    if (NetworkManager.IsServer)
                    {
                        // 如果当前是处于激活状态的服务器，且 NetworkManager 使用了场景管理，则用 NetworkManager 的 SceneManager 加载场景
                        NetworkManager.SceneManager.LoadScene(sceneName, loadSceneMode);
                    }
                }
            }
            else
            {
                // 使用 SceneManager 加载
                var loadOperation = SceneManager.LoadSceneAsync(sceneName, loadSceneMode);
                if (loadSceneMode == LoadSceneMode.Single)
                {
                    m_ClientLoadingScreen.StartLoadingScreen(sceneName);
                    m_LoadingProgressManager.LocalLoadOperation = loadOperation;
                }
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
        {
            if (!IsSpawned || NetworkManager.ShutdownInProgress)
            {
                m_ClientLoadingScreen.StopLoadingScreen();
            }
        }

        void OnSceneEvent(SceneEvent sceneEvent)
        {
            switch (sceneEvent.SceneEventType)
            {
                case SceneEventType.Load: // 服务器通知客户端加载某个场景
                    // 只在客户端或主机上执行
                    if (NetworkManager.IsClient)
                    {
                        // 只有在 Single 模式下加载场景时才启动新的加载界面，否则只是更新
                        if (sceneEvent.LoadSceneMode == LoadSceneMode.Single)
                        {
                            m_ClientLoadingScreen.StartLoadingScreen(sceneEvent.SceneName);
                            m_LoadingProgressManager.LocalLoadOperation = sceneEvent.AsyncOperation;
                        }
                        else
                        {
                            m_ClientLoadingScreen.UpdateLoadingScreen(sceneEvent.SceneName);
                            m_LoadingProgressManager.LocalLoadOperation = sceneEvent.AsyncOperation;
                        }
                    }
                    break;
                case SceneEventType.LoadEventCompleted: // 服务器通知客户端：所有客户端都已完成某个场景的加载
                    // 只在客户端或主机上执行
                    if (NetworkManager.IsClient)
                    {
                        m_ClientLoadingScreen.StopLoadingScreen();
                    }
                    break;
                case SceneEventType.Synchronize: // 服务器通知客户端开始同步场景
                {
                    // 只在非主机（host）的客户端上执行
                    if (NetworkManager.IsClient && !NetworkManager.IsHost)
                    {
                        if (NetworkManager.SceneManager.ClientSynchronizationMode == LoadSceneMode.Single)
                        {
                            // 如果使用 Single 的 ClientSynchronizationMode，则卸载当前已加载的所有附加（additive）
                            // 场景。在这种情况下，我们希望客户端只保留与服务器相同的场景。Netcode For GameObjects 在同步
                            // 过程中会自动把服务器已加载的所有场景加载到客户端。如果服务器的主场景与客户端的
                            // 主场景不同，它会先以 Single 模式加载该场景，并在此过程中卸载所有以附加方式加载的场景。
                            // 然而，如果服务器的主场景与客户端的主场景相同，它就不会自动卸载附加场景，所以
                            // 我们在这里手动卸载。
                            UnloadAdditiveScenes();
                        }
                    }
                    break;
                }
                case SceneEventType.SynchronizeComplete: // 客户端通知服务器：它们已完成同步
                    // 只在服务器上执行
                    if (NetworkManager.IsServer)
                    {
                        // 发送客户端 RPC，确保客户端在服务器处理完"客户端完成同步后需要做的事情"之后才停止加载界面；
                        // 例如服务器端完成的角色生成仍然应该被加载界面遮挡。
                        ClientStopLoadingScreenRpc(RpcTarget.Group(new[] { sceneEvent.ClientId }, RpcTargetUse.Temp));
                    }
                    break;
            }
        }

        void UnloadAdditiveScenes()
        {
            var activeScene = SceneManager.GetActiveScene();
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene != activeScene)
                {
                    SceneManager.UnloadSceneAsync(scene);
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void ClientStopLoadingScreenRpc(RpcParams clientRpcParams = default)
        {
            m_ClientLoadingScreen.StopLoadingScreen();
        }
    }
}
