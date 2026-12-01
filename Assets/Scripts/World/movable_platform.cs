using UnityEngine;
using UnityEngine.InputSystem;

public class movable_platform : MonoBehaviour
{
	public bool move_towards_start;
	public float speed;
	public float accuracy;
	public float target_m, target_n;
	public Vector3 velocity;

	private Vector3 start_point, end_point;
	private GameObject platform;
	private Renderer renderer;
	private MaterialPropertyBlock mat_prop_block;
	// Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		start_point = transform.Find("start").position;
		end_point = transform.Find("end").position;
		platform = transform.Find("platform").gameObject;
		renderer = platform.GetComponent<Renderer>();
		mat_prop_block = new MaterialPropertyBlock();
	}

	bool check_m_n(float m, float n)
	{
		return Vector2.Distance(new Vector2(m, n), new Vector2(target_m, target_n)) < accuracy;
	}

	// Update is called once per frame
	void Update()
	{
		renderer.GetPropertyBlock(mat_prop_block);
		mat_prop_block.SetFloat("m", target_m);
		mat_prop_block.SetFloat("n", target_n);
		//mat_prop_block.SetFloat("L", target_L);
		renderer.SetPropertyBlock(mat_prop_block);
		Vector2 mouse_pos = Mouse.current.position.ReadValue();
		float m = (float)(mouse_pos.x * 8.0 / Screen.width);
		float n = (float)((Screen.height - mouse_pos.y) * 8.0 / Screen.height);
		Debug.Log("m: " + m + " n: " + n);

		if (!(check_m_n(m, n) || check_m_n(n, m))) {
			velocity = new Vector3(0, 0, 0);
			return;
		}

		Vector3 target = move_towards_start ? start_point : end_point;
		Vector3 pos = platform.transform.position;
		pos = Vector3.MoveTowards(pos, target, speed * Time.deltaTime);

		if (pos == target)
			move_towards_start = !move_towards_start;

		velocity = pos - platform.transform.position;
		platform.transform.position = pos;
	}

	private void OnDrawGizmos()
	{
		Vector3 start = transform.Find("start").position;
		Vector3 end = transform.Find("end").position;

		Gizmos.color = Color.white;
		Gizmos.DrawLine(start, end);
		Gizmos.DrawSphere(start, 0.1f);
		Gizmos.DrawSphere(end, 0.1f);
	}
}
