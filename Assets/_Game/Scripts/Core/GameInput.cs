using UnityEngine;
using UnityEngine.InputSystem;

namespace VerdantRelics
{
    /// <summary>
    /// Bridges the project-wide input actions (Assets/Settings/InputSystem_Actions) to gameplay.
    /// Actions write to gameplay only through public members, from performed/canceled callbacks,
    /// so touch controls and verification scripts can drive the exact same paths.
    /// </summary>
    public class GameInput : MonoBehaviour
    {
        public PlayerController player;

        InputAction _move, _jump, _pause;

        void OnEnable()
        {
            var actions = InputSystem.actions;
            if (actions == null) { Debug.LogError("No project-wide input actions asset is registered."); return; }
            _move = actions.FindAction("Player/Move", true);
            _jump = actions.FindAction("Player/Jump", true);
            _pause = actions.FindAction("Player/Pause", true);

            _move.performed += OnMove;
            _move.canceled += OnMove;
            _jump.performed += OnJumpPerformed;
            _jump.canceled += OnJumpCanceled;
            _pause.performed += OnPause;
            actions.FindActionMap("Player").Enable();
        }

        void OnDisable()
        {
            if (_move == null) return;
            _move.performed -= OnMove;
            _move.canceled -= OnMove;
            _jump.performed -= OnJumpPerformed;
            _jump.canceled -= OnJumpCanceled;
            _pause.performed -= OnPause;
        }

        void OnMove(InputAction.CallbackContext ctx)
        {
            if (player) player.SetMove(ctx.ReadValue<Vector2>());
        }

        void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            var loop = GameLoop.Instance;
            if (loop == null) return;
            switch (loop.State)
            {
                case RunState.Ready: loop.StartRun(); break;     // start input
                case RunState.Won:
                case RunState.Lost: if (loop.CanLeaveEndScreen) loop.Restart(); break; // restart input
                case RunState.Running: if (player) player.JumpPressed(); break;
            }
        }

        void OnJumpCanceled(InputAction.CallbackContext ctx)
        {
            if (player) player.JumpReleased();
        }

        void OnPause(InputAction.CallbackContext ctx)
        {
            GameLoop.Instance?.TogglePause();
        }
    }
}
