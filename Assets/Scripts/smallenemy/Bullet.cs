using UnityEngine;

// 子弹：被ShootController克隆出来后，自己管自己的移动、范围检测、碰撞销毁
public class Bullet : MonoBehaviour
{
    private int dir;              // 飞行方向：1=向右，-1=向左
    private float speed;          // 飞行速度
    private float minX, maxX;     // 地图左右边界
    private float minY, maxY;     // 地图上下边界
    private bool alreadyHit;      // 是不是已经打过一个人了
    private ShootController shoot; // 记住发射者
    private Attack attackData;    // ⭐ 子弹伤害数据（从敌人身上传过来的Attack组件）

    // ShootController 创建子弹后调这个方法
    public void Setup(int d, float s, float xMin, float xMax, float yMin, float yMax, ShootController sender, Attack atk)
    {
        dir = d;
        speed = s;
        minX = xMin;
        maxX = xMax;
        minY = yMin;
        maxY = yMax;
        shoot = sender;
        attackData = atk;
        alreadyHit = false;

        // 子弹图默认朝右，向右飞(dir=1)保持原样scale=1，向左飞(dir=-1)镜像scale=-1
        transform.localScale = new Vector3(dir > 0 ? 1 : -1, 1, 1);
    }

    private void Update()
    {
        float move = dir * speed * Time.deltaTime;
        transform.position += new Vector3(move, 0, 0);

        if (transform.position.x < minX || transform.position.x > maxX ||
            transform.position.y < minY || transform.position.y > maxY)
        {
            Die();
        }
    }

    // 碰撞检测
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (alreadyHit) return;

        if (other.gameObject.layer == 7)
        {
            alreadyHit = true;

            // ⭐ 用敌人身上传过来的 Attack 组件扣血，不再自己 GetComponent
            if (attackData != null)
            {
                other.GetComponent<Character>()?.TakeDamage(attackData);
            }
            else
            {
                Debug.LogError($"💥 子弹没有 attackData！敌人身上没挂 Attack 组件？");
            }

            Die();
        }
    }

    private void Die()
    {
        if (shoot != null)
        {
            shoot.RemoveBullet(this);
        }
        Destroy(gameObject);
    }
}
