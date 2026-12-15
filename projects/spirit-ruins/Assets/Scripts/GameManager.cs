using SpiritRuins.Title;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public int totalPoint;
    public int stagePoint;
    public int stageIndex;
    public int health;
    public PlayerMove player;
    public GameObject[] Stages;
    public Transform[] SpawnPoints;

    public Image[] UIhealth;
    public Text UIPoint;
    public Text UIStage;
    public GameObject UIRestartBtn;

    private bool trackProgress;

    void Start()
    {
        if (player.TryGetComponent(out AudioSource playerAudio))
        {
            playerAudio.volume = TitleSession.EffectsVolume;
        }

        trackProgress = TitleSession.ConsumeLaunch(out TitleSession.Checkpoint checkpoint);
        if (!trackProgress)
        {
            return;
        }

        if (checkpoint != null && checkpoint.stage < Stages.Length && checkpoint.health <= UIhealth.Length)
        {
            Stages[stageIndex].SetActive(false);
            stageIndex = checkpoint.stage;
            Stages[stageIndex].SetActive(true);
            totalPoint = checkpoint.score;
            health = checkpoint.health;
            for (int i = health; i < UIhealth.Length; i++)
            {
                UIhealth[i].color = new Color(1, 0, 0, 0.4f);
            }
            UIStage.text = "STAGE " + (stageIndex + 1);
            PlayerReposition();
        }

        TitleSession.SaveCheckpoint(stageIndex, totalPoint, health);
    }

    void Update()
    {
        if (trackProgress && Input.GetKeyDown(KeyCode.Escape) &&
            Application.CanStreamedLevelBeLoaded(TitleSession.TitleScene))
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(TitleSession.TitleScene);
            return;
        }

        UIPoint.text = (totalPoint + stagePoint).ToString();
    }

    public void NextStage()
    {
        //Change Stage
        bool hasNextStage = stageIndex < Stages.Length - 1;
        if (hasNextStage)
        {
            Stages[stageIndex].SetActive(false);
            stageIndex++;
            Stages[stageIndex].SetActive(true);
            PlayerReposition();

            UIStage.text = "STAGE " + (stageIndex + 1);
        }
        else // Game Clear
        {
            //Player Control Lock
            Time.timeScale = 0;
            //Result UI
            Debug.Log("게임 클리어");
            //Retry Button UI
            Text btnText = UIRestartBtn.GetComponentInChildren<Text>();
            btnText.text = "Clear!";
            ViewBtn();
        }

        //Calculate Point
        totalPoint += stagePoint;
        stagePoint = 0;

        if (trackProgress)
        {
            if (hasNextStage)
            {
                TitleSession.SaveCheckpoint(stageIndex, totalPoint, health);
            }
            else
            {
                TitleSession.ClearCheckpoint();
            }
        }
    }

    public void HealthDown()
    {
        if (health > 1)
        {
            health--;
            UIhealth[health].color = new Color(1, 0, 0, 0.4f);
        }
        else
        {
            //All Health UI Off
            UIhealth[0].color = new Color(1, 0, 0, 0.4f);
            //Player Die Effect
            player.OnDie();
            //Result UI
            Debug.Log("죽었습니다..");
            //Restart UI
            UIRestartBtn.SetActive(true);
        }

    }

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            //Player Reposition
            if(health>1)
            {
                PlayerReposition();
            }
        }
    }


    void PlayerReposition()
    {
        // 고정된 (0,0,-1) 대신, 현재 스테이지 인덱스에 맞는 스폰 포인트 위치를 사용합니다.
        if (SpawnPoints.Length > stageIndex && SpawnPoints[stageIndex] != null)
        {
            player.transform.position = SpawnPoints[stageIndex].position;
        }
        else
        {
            // 만약 스폰 포인트를 안 만들었다면 기본 위치로 (보험용)
            player.transform.position = new Vector3(0, 0, -1);
        }

        player.VeclocityZero();
    }

    void ViewBtn()
    {
        UIRestartBtn.SetActive(true);
    }    
    public void Restart()
    {
        Time.timeScale = 1;
        if (trackProgress)
        {
            TitleSession.BeginGame(null);
        }

        SceneManager.LoadScene(gameObject.scene.name);
    }
}
