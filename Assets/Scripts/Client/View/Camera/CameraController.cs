using SparkAge.Client.Controls;
using SparkAge.Controller.Network;
using SparkAge.Framework.EventCenter;
using SparkAge.Framework.Hex;
using SparkAge.Core.Hex;
using SparkAge.Core.Units;
using System.Collections;
using UnityEngine;
using static SparkAge.Framework.EventCenter.EventDefine;

namespace SparkAge.View
{
    public class CameraController : MonoBehaviour
    {
        [SerializeField] float pitch = 50f;//俯仰角
        [SerializeField] float distance = 15f;//相机到关注点的距离
        [SerializeField] float minDistance = 5f, maxDistance = 30f;//相机到关注点的距离上下限
        [SerializeField] float moveSpeed = 0.03f;//水平拖拽速度
        [SerializeField] float scrollSpeed = 2f;//滚轮缩放速度

        //关注点
        Vector3 target;
        //地图中心和边界
        Vector3 center, topRight, bottomLeft;
        bool isBlocking = false;

        readonly InputReader input = new InputReader();

        /// <summary>
        /// 摄像机位置初始化：地图中央
        /// </summary>
        public void Init(HexCoord center, HexCoord topRight, HexCoord bottomLeft, float hexSize)
        {
            this.center = HexLayout.HexToPixel(center, hexSize, 0);
            this.topRight = HexLayout.HexToPixel(topRight, hexSize, 0);
            this.bottomLeft = HexLayout.HexToPixel(bottomLeft, hexSize, 0);

            this.target = HexLayout.HexToPixel(center, hexSize, 0);
            transform.rotation = Quaternion.Euler(pitch, 0, 0);

            // 立即把相机摆到位。之前只在拖动/缩放时才写 transform.position，
            // 于是读档、重连这种没触发"初始移民"事件的路径会停在场景默认位置，画面空白。
            transform.position = this.target - transform.forward * distance;

            EventCenter.Instance.AddListener<InitialSettlers>(OnInitialSettlers);
        }

        /// <summary>把镜头对准某个格子（读档/重连后定位到自己的单位或城市）</summary>
        public void FocusOn(HexCoord hex, float hexSize)
        {
            target = HexLayout.HexToPixel(hex, hexSize, 0);
            transform.position = target - transform.forward * distance;
        }
        void LateUpdate()
        {
            if (isBlocking) return;

            //中键滚轮缩放
            float scroll = input.ScrollDelta;
            if (scroll != 0)
                PerspectiveZoom(scroll);

            //中键拖拽
            if (input.PanHeld)
                CameraMove();
        }
        private void OnDestroy()
        {
            EventCenter.Instance.RemoveListener<InitialSettlers>(OnInitialSettlers);
        }

        private void OnInitialSettlers(InitialSettlers e)
        {
            Unit unit = e.Settlers.Find(
                s => s.Owner == NetworkMgr.Instance.MyPlayerId);

            if (unit == null)
                return;

            ChangeTarget(HexLayout.HexToPixel(unit.Position, 1f, 0));
        }

        /// <summary>
        /// 摄像机移动
        /// </summary>
        private void CameraMove()
        {
            // 鼠标位移 → 世界平面位移（要乘相机朝向，否则旋转后方向错乱）
            Vector2 pan = input.PanDelta;
            Vector3 delta = new Vector3(-pan.x, 0, -pan.y) * distance * moveSpeed;
            //限制关注点移动范围
            float posX = Mathf.Clamp(target.x + delta.x, bottomLeft.x, topRight.x);
            float posY = Mathf.Clamp(target.z + delta.z, bottomLeft.z, topRight.z);
            target = new Vector3(posX, target.y, posY);
            //相机实时对准关注点
            transform.position = target - transform.forward * distance;
        }
        /// <summary>
        /// 摄像机缩放
        /// </summary>
        /// <param name="scroll"></param>
        private void PerspectiveZoom(float scroll)
        {
            //摄像机缩放
            distance = Mathf.Clamp(distance - scroll * scrollSpeed, minDistance, maxDistance);
            transform.position = target - transform.forward * distance;
        }
        private Coroutine changeTarget;
        public void ChangeTarget(Vector3 target)
        {
            if(changeTarget != null)
            {
                StopCoroutine(changeTarget);
            }
            this.target = target;
            isBlocking = true;
            changeTarget = StartCoroutine(ChangeTargetSequence(target - transform.forward * distance));
        }
        IEnumerator ChangeTargetSequence(Vector3 newTarget)
        {
            while (Vector3.Distance(transform.position, newTarget) > 0.01f) 
            {
                transform.position = Vector3.Lerp(transform.position, newTarget, Time.deltaTime * 10);
                yield return null;
            }
            transform.position = newTarget;
            isBlocking = false;
            changeTarget = null;
        }
    }

}