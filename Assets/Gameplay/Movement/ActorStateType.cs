namespace GreatVoyage.Movement
{
    public enum ActorStateType
    {
        None = 0,
        Idle = 1,
        Move = 2,
        Working = 3,
        Living = 4
    }

    // 가구 에셋과 저장 데이터에 기록된 기존 작업 번호를 유지한다.
    public enum WorkingType
    {
        None = 0,
        Fishing = 100,
        Repair = 101,
        Cleaning = 102,
        Cooking = 103,
        Steering = 104,
        Cannon = 105,
        Transport = 106
    }

    public enum LivingType
    {
        None = 0,
        Eating = 200,
        Sleeping = 201,
        Toilet = 202,
        Washing = 203,
        Resting = 204
    }
}
