using SparkAge.Core.StaticInfos;

namespace SparkAge.Core.Players
{
    public class PlayerState
    {
        public int ID;
        public string Name;
        public CharacterInfo CharacterInfo;
        public bool IsAi;
        public bool IsAlive; // 是否存活

        public PlayerState(int id, string name, CharacterInfo characterInfo, bool isAi = false, bool isAlive = true)
        {
            ID = id;
            Name = name;
            CharacterInfo = characterInfo;
            IsAlive = isAlive;
            IsAi = isAi;
        }
    }
}
