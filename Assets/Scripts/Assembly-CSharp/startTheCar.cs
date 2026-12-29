using System;
using UnityEngine;

[Serializable]
public class startTheCar : MonoBehaviour
{
	public GameObject gameController;

	public virtual void Start()
	{
	}

	public virtual void Update()
	{
		if (GTM.GTMInput.KeyDown(KeyCode.E))
		{
			((checkTheCar)gameController.GetComponent(typeof(checkTheCar))).startCar();
		}
	}
}
