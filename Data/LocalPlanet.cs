using System;
using System.Threading;
using static PlanetWormhole.Constants;
using static PlanetWormhole.Util.Functions;

namespace PlanetWormhole.Data
{
    internal class LocalPlanet
    {
        public int[] produced;
        public int[] served;
        public int[] buffer;
        public int inc;
        public int consumedProliferator;
        /// <summary>本周期 MK1 消耗量（供生产统计分档）</summary>
        public int consumedProliferatorMk1;
        /// <summary>本周期 MK2 消耗量（供生产统计分档）</summary>
        public int consumedProliferatorMk2;
        /// <summary>本周期 MK3 消耗量（供生产统计分档）</summary>
        public int consumedProliferatorMk3;
        public int sumSpray;
        public bool spray;
        /// <summary>当前生效的增产剂能力值，由 Spray() 选定档位时更新，各消耗点按此值扣点/发点</summary>
        public int activeAbility;
        public PlanetFactory factory = null!;
        public Cosmic cosmic = null!;
        public AutoResetEvent completeSignal;
        /// <summary>本周期射线接收站选定的透镜 id，仅在 Register→Consume 之间传递，Reset 时清空</summary>
        private int[] receiverCatalystIds = new int[0];
        private uint r;

        private static readonly ThreadLocal<Random> rng = new(() => new Random());

        public LocalPlanet()
        {
            produced = new int[MAX_ITEM_COUNT];
            served = new int[MAX_ITEM_COUNT];
            buffer = new int[MAX_ITEM_COUNT];
            Init();
            completeSignal = new AutoResetEvent(false);
        }

        public void Init()
        {
            Array.Clear(buffer, 0, MAX_ITEM_COUNT);
            inc = 0;
            activeAbility = INC_ABILITY_MK3;
        }

        public void SetFactory(PlanetFactory factory)
        {
            this.factory = factory;
            int genLength = factory.powerSystem.genPool.Length;
            if (receiverCatalystIds.Length != genLength)
            {
                receiverCatalystIds = new int[genLength];
            }
        }

        public void SetCosmic(Cosmic cosmic)
        {
            this.cosmic = cosmic;
        }
        public void PatchPlanet(object? stateInfo = null)
        {
            Reset();
            RegisterTrash();
            RegisterPowerSystem();
            RegisterTurret();
            RegisterMiner();
            RegisterAssembler();
            RegisterFractionator();
            RegisterLab();
            RegisterEjector();
            RegisterSilo();
            RegisterStorage();
            RegisterStation();
            RegisterRayReceiverLens();
            Spray();
            ConsumeBuffer();
            ConsumeTrash();
            ConsumeStorage();
            ConsumePowerSystem();
            ConsumeTurret();
            ConsumeMiner();
            ConsumeFractionator();
            ConsumeAssembler();
            ConsumeLab();
            ConsumeEjector();
            ConsumeSilo();
            ConsumeStation();
            completeSignal.Set();
        }

        private void Reset()
        {
            Array.Clear(produced, 0, MAX_ITEM_COUNT);
            Array.Clear(served, 0, MAX_ITEM_COUNT);
            Array.Clear(receiverCatalystIds, 0, receiverCatalystIds.Length);
            spray = true;
            sumSpray = 0;
            consumedProliferator = 0;
            consumedProliferatorMk1 = 0;
            consumedProliferatorMk2 = 0;
            consumedProliferatorMk3 = 0;
            r = (uint) rng.Value.Next();
        }

        private void RegisterAssembler()
        {
            AssemblerComponent[] pool = factory.factorySystem.assemblerPool;

            for (int i = 1; i < factory.factorySystem.assemblerCursor; i++)
            {
                if (pool[i].id == i && pool[i].recipeId > 0)
                {
                    ref var ptr = ref pool[i];
                    for (int j = 0; j < ptr.produced.Length; j++)
                    {
                        if (ptr.produced[j] > 0)
                        {
                            produced[ptr.recipeExecuteData.products[j]] += ptr.produced[j];
                        }
                    }
                    for (int j = 0; j < ptr.recipeExecuteData.requireCounts.Length; j++)
                    {
                        if (ptr.needs[j] > 0)
                        {
                            int count = _positive(3 * ptr.recipeExecuteData.requireCounts[j] - ptr.served[j]);
                            sumSpray += count;
                            served[ptr.needs[j]] += count;
                        }
                    }
                }
            }
        }

        private void ConsumeAssembler()
        {
            AssemblerComponent[] pool = factory.factorySystem.assemblerPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.assemblerCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.assemblerCursor - 1)) + 1;
                if (pool[i].id == i && pool[i].recipeId > 0)
                {
                    ref var ptr = ref pool[i];
                    for (int j = 0; j < ptr.produced.Length; j++)
                    {
                        if (ptr.produced[j] > 0)
                        {
                            int itemId = ptr.recipeExecuteData.products[j];
                            _produce(itemId, served, ref ptr.produced[j], ref count);
                        }
                    }
                    if (ptr.produced.Length > 1)
                    {
                        int len = ptr.produced.Length;
                        switch (ptr.recipeType)
                        {
                            case ERecipeType.Smelt:
                                for (int j = 0; j < len; j++)
                                {
                                    if (ptr.produced[j] + ptr.recipeExecuteData.productCounts[j] > 100
                                        && buffer[ptr.recipeExecuteData.products[j]] < BUFFER_SIZE)
                                    {
                                        ptr.produced[j] -= ptr.recipeExecuteData.productCounts[j];
                                        buffer[ptr.recipeExecuteData.products[j]] += ptr.recipeExecuteData.productCounts[j];
                                    }
                                }
                                break;
                            case ERecipeType.Assemble:
                                for (int j = 0; j < len; j++)
                                {
                                    if (ptr.produced[j] > ptr.recipeExecuteData.productCounts[j] * 9
                                        && buffer[ptr.recipeExecuteData.products[j]] < BUFFER_SIZE)
                                    {
                                        ptr.produced[j] -= ptr.recipeExecuteData.productCounts[j];
                                        buffer[ptr.recipeExecuteData.products[j]] += ptr.recipeExecuteData.productCounts[j];
                                    }
                                }
                                break;
                            default:
                                for (int j = 0; j < len; j++)
                                {
                                    if (ptr.produced[j] > ptr.recipeExecuteData.productCounts[j] * 19
                                        && buffer[ptr.recipeExecuteData.products[j]] < BUFFER_SIZE)
                                    {
                                        ptr.produced[j] -= ptr.recipeExecuteData.productCounts[j];
                                        buffer[ptr.recipeExecuteData.products[j]] += ptr.recipeExecuteData.productCounts[j];
                                    }
                                }
                                break;
                        }
                    }
                    for (int j = 0; j < ptr.recipeExecuteData.requireCounts.Length; j++)
                    {
                        if (ptr.needs[j] > 0)
                        {
                            int itemId = ptr.needs[j];
                            _serve(itemId, produced, ref ptr.served[j], 3 * ptr.recipeExecuteData.requireCounts[j], ref count);
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.incServed[j] += activeAbility * count;
                            }
                        }
                    }
                }
            }
        }

        private void RegisterStation()
        {
            StationComponent[] pool = factory.transport.stationPool;
            for (int i = 1; i < factory.transport.stationCursor; i++)
            {
                var ptr = pool[i];
                if (ptr != null && ptr.id == i && ptr.storage != null)
                {                    
                    StationStore[] storage = pool[i].storage;
                    for (int j = 0; j < storage.Length; j++)
                    {
                        if (storage[j].itemId > 0)
                        {
                            if (storage[j].localLogic == ELogisticStorage.Supply)
                            {
                                produced[storage[j].itemId] += storage[j].count;
                            }
                            else if (storage[j].localLogic == ELogisticStorage.Demand)
                            {
                                int count = _positive(storage[j].max - storage[j].count);
                                served[storage[j].itemId] += count;
                            }
                        }
                    }
                    if (ptr.needs[5] == WARPER && factory.gameData.history.TechUnlocked(SHIP_ENGINE_4))
                    {
                        served[WARPER] += _positive(ptr.warperMaxCount - ptr.warperCount);
                    }
                }
            }
        }

        private void ConsumeStation()
        {
            StationComponent[] pool = factory.transport.stationPool;
            int count = 0;
            for (int k = 1; k < factory.transport.stationCursor; k++)
            {
                int i = (int)((r + k) % (factory.transport.stationCursor - 1)) + 1;
                var ptr = pool[i];
                if (ptr != null && ptr.id == i && ptr.storage != null)
                {
                    if (ptr.needs[5] == WARPER && factory.gameData.history.TechUnlocked(SHIP_ENGINE_4))
                    {
                        _serve(WARPER, produced, ref ptr.warperCount, ptr.warperMaxCount, ref count);
                    }
                }
            }
            for (int k = 1; k < factory.transport.stationCursor; k++)
            {
                int i = (int)((r + k) % (factory.transport.stationCursor - 1)) + 1;
                var ptr = pool[i];
                if (ptr != null && ptr.id == i && ptr.storage != null)
                {
                    StationStore[] storage = ptr.storage;
                    for (int j = 0; j < storage.Length; j++)
                    {
                        if (storage[j].itemId > 0)
                        {
                            int itemId = storage[j].itemId;
                            if (storage[j].localLogic == ELogisticStorage.Supply)
                            {
                                _produce(itemId, served, ref storage[j].count, ref count);
                                int incAdd = _split_inc(storage[j].inc, count);
                                storage[j].inc -= incAdd;
                                inc += incAdd;
                            } else if (storage[j].localLogic == ELogisticStorage.Demand)
                            {
                                _serve(itemId, produced, ref storage[j].count, storage[j].max, ref count);
                            }
                        }
                    }
                }
            }
        }

        private void RegisterPowerSystem()
        {
            PowerGeneratorComponent[] pool = factory.powerSystem.genPool;
            for (int i = 1; i < factory.powerSystem.genCursor; i++)
            {
                if (pool[i].id == i)                
                {
                    ref var ptr = ref pool[i];
                    if (factory.gameData.history.TechUnlocked(IONOSPHERIC_TECH) && ptr.productId > 0)
                    {
                        produced[ptr.productId] += (int) ptr.productCount;
                    }
                    int[] fuelNeeds = ItemProto.fuelNeeds[ptr.fuelMask];
                    int itemId = ResolveFuelId(ref ptr, fuelNeeds);
                    if (itemId > 0)
                    {
                        int count = _positive(10 - ptr.fuelCount);
                        sumSpray += count;
                        served[itemId] += count;
                    }
                }
            }
            PowerExchangerComponent[] excPool = factory.powerSystem.excPool;
            for (int i = 1; i < factory.powerSystem.excCursor; i++)
            {
                ref var ptr = ref excPool[i];
                if (ptr.id == i && ptr.fullId > 0 && ptr.emptyId > 0)
                {
                    if (_float_equal(ptr.targetState, 1.0f))
                    {
                        produced[ptr.fullId] += ptr.fullCount;
                        int count = _positive(PowerExchangerComponent.maxCount - ptr.emptyCount);
                        sumSpray += count;
                        served[ptr.emptyId] += count;
                    } else if (_float_equal(ptr.targetState, -1.0f))
                    {
                        produced[ptr.emptyId] += ptr.emptyCount;
                        int count = _positive(PowerExchangerComponent.maxCount - ptr.fullCount);
                        sumSpray += count;
                        served[ptr.fullId] += count;
                    }
                }
            }
        }

        /// <summary>
        /// 判断指定燃料是否属于该发电设施 fuelMask 允许的燃料列表，防止槽位复用时串入其他建筑的燃料。
        /// </summary>
        private static bool IsAllowedFuel(int itemId, int[] fuelNeeds)
        {
            if (itemId <= 0 || fuelNeeds == null || fuelNeeds.Length == 0)
            {
                return false;
            }
            for (int i = 0; i < fuelNeeds.Length; i++)
            {
                if (fuelNeeds[i] == itemId)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 在仓库与物流塔产出汇总完成后登记射线接收站透镜需求：已有透镜沿用 catalystId，
        /// 空槽按能力值从高到低选有库存的透镜（无高级自动回退低级），选定结果记入本周期数组供消费阶段同源使用。
        /// </summary>
        private void RegisterRayReceiverLens()
        {
            if (!factory.gameData.history.TechUnlocked(IONOSPHERIC_TECH))
            {
                return;
            }
            PowerGeneratorComponent[] pool = factory.powerSystem.genPool;
            for (int i = 1; i < factory.powerSystem.genCursor; i++)
            {
                if (pool[i].id != i)
                {
                    continue;
                }
                ref var ptr = ref pool[i];
                if (ptr.catalystId <= 0 && !PlanetWormhole.EnableLensSupply())
                {
                    continue;
                }
                int catalystId = ResolveCatalystId(ref ptr);
                if (catalystId <= 0)
                {
                    continue;
                }
                receiverCatalystIds[i] = catalystId;
                int count = _positive(PowerGeneratorComponent.kMaxCatalystCount - ptr.catalystCount);
                sumSpray += count;
                served[catalystId] += count;
            }
        }

        /// <summary>
        /// 确定射线接收站本周期使用的透镜 id：已有透镜沿用 catalystId，空槽按 catalystAbilityById
        /// 在 catalystNeeds[catalystMask] 中从高到低选能力值最高且有库存的透镜（无高级则回退低级），不硬编码物品 ID。
        /// </summary>
        private int ResolveCatalystId(ref PowerGeneratorComponent ptr)
        {
            if (ptr.catalystId > 0)
            {
                return ptr.catalystId;
            }
            int[] catalystNeeds = ItemProto.catalystNeeds[ptr.catalystMask];
            float[] abilities = ItemProto.catalystAbilityById;
            if (catalystNeeds == null || catalystNeeds.Length == 0 || abilities == null)
            {
                return 0;
            }
            int best = 0;
            float bestAbility = 0f;
            for (int i = 0; i < catalystNeeds.Length; i++)
            {
                int itemId = catalystNeeds[i];
                if (itemId <= 0 || itemId >= abilities.Length || itemId >= produced.Length || produced[itemId] <= 0)
                {
                    continue;
                }
                float ability = abilities[itemId];
                if (ability > bestAbility)
                {
                    best = itemId;
                    bestAbility = ability;
                }
            }
            return best;
        }

        /// <summary>
        /// 确定并恢复发电设施本周期使用的燃料 id：仅采纳 fuelNeeds 内的合法 fuelId；
        /// 丢失或非法时依次尝试 curFuelId、fuelNeeds[0]，
        /// 并写回纠正 fuelId，确保登记与消费同源且不跨建筑类型串燃料。
        /// </summary>
        private int ResolveFuelId(ref PowerGeneratorComponent ptr, int[] fuelNeeds)
        {
            if (IsAllowedFuel(ptr.fuelId, fuelNeeds))
            {
                return ptr.fuelId;
            }
            int itemId = 0;
            if (IsAllowedFuel(ptr.curFuelId, fuelNeeds))
            {
                itemId = ptr.curFuelId;
            }
            else if (fuelNeeds != null && fuelNeeds.Length > 0)
            {
                itemId = fuelNeeds[0];
            }
            if (itemId <= 0)
            {
                return 0;
            }
            ptr.SetNewFuel(itemId, 0, 0);
            return itemId;
        }

        private void ConsumePowerSystem()
        {
            PowerGeneratorComponent[] pool = factory.powerSystem.genPool;
            int count = 0;
            for (int k = 1; k < factory.powerSystem.genCursor; k++)
            {
                int i = (int)((r + k) % (factory.powerSystem.genCursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i)
                {                    
                    if (factory.gameData.history.TechUnlocked(IONOSPHERIC_TECH))
                    {
                        int catalystId = receiverCatalystIds[i];
                        if (catalystId > 0)
                        {
                            count = _positive(Math.Min(PowerGeneratorComponent.kMaxCatalystCount - ptr.catalystCount, produced[catalystId]));
                            if (count > 0)
                            {
                                produced[catalystId] -= count;
                                int catalystIncAdd = spray ? count * activeAbility : 0;
                                ptr.SetNewCatalyst(catalystId, (short)(ptr.catalystCount + count), (short)(ptr.catalystInc + catalystIncAdd));
                                if (spray)
                                {
                                    inc -= catalystIncAdd;
                                }
                            }
                        }
                        if (ptr.productId > 0)
                        {
                            int itemId = ptr.productId;
                            if (served[itemId] > 0)
                            {
                                count = Math.Min((int)ptr.productCount, served[itemId]);
                                served[itemId] -= count;
                                ptr.productCount -= count;
                            }
                        }
                    }
                    if (ptr.fuelId > 0)
                    {
                        int itemId = ptr.fuelId;
                        if (produced[itemId] > 0)
                        {
                            count = _positive(Math.Min(10 - ptr.fuelCount, produced[itemId]));
                            produced[itemId] -= count;
                            ptr.fuelCount += (short) count;
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.fuelInc += (short) (activeAbility * count);
                            }
                        }
                    }
                }
            }
            PowerExchangerComponent[] excPool = factory.powerSystem.excPool;
            for (int k = 1; k < factory.powerSystem.excCursor; k++)
            {
                int i = (int)((r + k) % (factory.powerSystem.excCursor - 1)) + 1;
                ref var ptr = ref excPool[i];
                if (ptr.id == i && ptr.fullId > 0 && ptr.emptyId > 0)
                {
                    int fullIndex = ptr.fullId;
                    int emptyIndex = ptr.emptyId;
                    if (_float_equal(ptr.targetState, 1.0f))
                    {
                        if (served[fullIndex] > 0)
                        {
                            count = Math.Min(ptr.fullCount, served[fullIndex]);
                            served[fullIndex] -= count;
                            ptr.fullCount -= (short) count;
                            int incAdd = _split_inc(ptr.fullInc, count);
                            ptr.fullInc -= (short) incAdd;
                            inc += incAdd;
                        }
                        if (produced[emptyIndex] > 0)
                        {
                            count = _positive(Math.Min(PowerExchangerComponent.maxCount - ptr.emptyCount, produced[emptyIndex]));
                            produced[emptyIndex] -= count;
                            ptr.emptyCount += (short) count;
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.emptyInc += (short)(activeAbility * count);
                            }
                        }
                    }
                    else if (_float_equal(ptr.targetState, -1.0f))
                    {
                        if (served[emptyIndex] > 0)
                        {
                            count = Math.Min(ptr.emptyCount, served[emptyIndex]);
                            served[emptyIndex] -= count;
                            ptr.emptyCount -= (short)count;
                            int incAdd = _split_inc(ptr.emptyInc, count);
                            ptr.emptyInc -= (short) incAdd;
                            inc += incAdd;
                        }
                        if (produced[fullIndex] > 0)
                        {
                            count = _positive(Math.Min(PowerExchangerComponent.maxCount - ptr.fullCount, produced[fullIndex]));
                            produced[fullIndex] -= count;
                            ptr.fullCount += (short)count;
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.fullInc += (short)(activeAbility * count);
                            }
                        }
                    }
                }
            }
        }

        private void RegisterMiner()
        {
            MinerComponent[] pool = factory.factorySystem.minerPool;
            for (int i = 1; i < factory.factorySystem.minerCursor; i++)
            {
                if (pool[i].id == i)
                {
                    ref var ptr = ref pool[i];
                    if (ptr.productId > 0)
                    {
                        produced[ptr.productId] += ptr.productCount;
                    }
                }
            }
        }

        private void ConsumeMiner()
        {
            MinerComponent[] pool = factory.factorySystem.minerPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.minerCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.minerCursor - 1)) + 1;
                if (pool[i].id == i)
                {
                    ref var ptr = ref pool[i];
                    if (ptr.productId > 0)
                    {
                        int itemId = ptr.productId;
                        _produce(itemId, served, ref ptr.productCount, ref count);
                    }
                }
            }
        }

        /// <summary>计算研究站矩阵槽补货个数：余额低于 36000 即至少补 1 个，按 3600 点向上取整。</summary>
        private static int _labQuota(int matrixServed)
        {
            return _positive((LabComponent.maxAutoServe - matrixServed + TechProto.kPointPerItem - 1) / TechProto.kPointPerItem);
        }

        /// <summary>按矩阵物品 ID 定位 matrixServed 的固定槽位索引，与 needs 的压缩需求列表区分。</summary>
        private static int _labMatrixIndex(int itemId)
        {
            if (itemId <= 0 || LabComponent.matrixIds == null) return -1;
            return Array.IndexOf(LabComponent.matrixIds, itemId);
        }

        private void RegisterLab()
        {
            LabComponent[] pool = factory.factorySystem.labPool;
            for (int i = 1; i < factory.factorySystem.labCursor; i++)
            {
                ref var ptr = ref pool[i];
                if (ptr.id == i && !ptr.researchMode && ptr.recipeId > 0)
                {
                    if (ptr.recipeExecuteData.productCounts != null && ptr.recipeExecuteData.productCounts.Length > 0)
                    {
                        for (int j = 0; j < ptr.recipeExecuteData.productCounts.Length; j++)
                        {
                            produced[ptr.recipeExecuteData.products[j]] += ptr.produced[j];
                        }
                    }
                    for (int j = 0; j < ptr.needs.Length; j++)
                    {
                        if (ptr.needs[j] > 0)
                        {
                            int count = _positive(4 - ptr.served[j]);
                            sumSpray += count;
                            served[ptr.needs[j]] += count;
                        }
                    }
                }
                if (ptr.id == i && ptr.researchMode && ptr.needs != null && ptr.matrixServed != null)
                {
                    for (int j = 0; j < ptr.needs.Length; j++)
                    {
                        int itemId = ptr.needs[j];
                        if (itemId <= 0) continue;
                        int m = _labMatrixIndex(itemId);
                        if (m < 0 || m >= ptr.matrixServed.Length) continue;
                        int count = _labQuota(ptr.matrixServed[m]);
                        sumSpray += count;
                        served[itemId] += count;
                    }
                }
            }
        }
        

        private void ConsumeLab()
        {
            LabComponent[] pool = factory.factorySystem.labPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.labCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.labCursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i && !ptr.researchMode && ptr.recipeId > 0)
                {
                    if (ptr.recipeExecuteData.productCounts != null && ptr.recipeExecuteData.productCounts.Length > 0)
                    {
                        for (int j = 0; j < ptr.recipeExecuteData.productCounts.Length; j++)
                        {
                            int itemId = ptr.recipeExecuteData.products[j];
                            _produce(itemId, served, ref ptr.produced[j], ref count);
                        }
                    }
                    for (int j = 0; j < ptr.needs.Length; j++)
                    {
                        if (ptr.needs[j] > 0)
                        {
                            int itemId = ptr.needs[j];
                            _serve(itemId, produced, ref ptr.served[j], 4, ref count);
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.incServed[j] += activeAbility * count;
                            }
                        }
                    }
                }
                if (ptr.id == i && ptr.researchMode && ptr.needs != null && ptr.matrixServed != null)
                {
                    for (int j = 0; j < ptr.needs.Length; j++)
                    {
                        int itemId = ptr.needs[j];
                        if (itemId <= 0) continue;
                        int m = _labMatrixIndex(itemId);
                        if (m < 0 || m >= ptr.matrixServed.Length) continue;
                        if (produced[itemId] > 0)
                        {
                            count = _positive(Math.Min(_labQuota(ptr.matrixServed[m]), produced[itemId]));
                            produced[itemId] -= count;
                            ptr.matrixServed[m] += count * TechProto.kPointPerItem;
                            if (spray)
                            {
                                inc -= count * activeAbility;
                                ptr.matrixIncServed[m] += activeAbility * count * TechProto.kPointPerItem;
                            }
                        }
                    }
                }
            }
        }

        private void RegisterEjector()
        {
            EjectorComponent[] pool = factory.factorySystem.ejectorPool;
            for (int i = 1; i < factory.factorySystem.ejectorCursor; i++)
            {
                ref var ptr = ref pool[i];
                if (ptr.id == i && ptr.bulletId > 0)
                {
                    int count = _positive(20 - ptr.bulletCount);
                    sumSpray += count;
                    served[ptr.bulletId] += count;
                }
            }
        }

        private void ConsumeEjector()
        {
            EjectorComponent[] pool = factory.factorySystem.ejectorPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.ejectorCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.ejectorCursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i && ptr.bulletId > 0)
                {
                    int itemId = ptr.bulletId;
                    _serve(itemId, produced, ref ptr.bulletCount, 20, ref count);
                    if (spray)
                    {
                        inc -= count * activeAbility;
                        ptr.bulletInc += activeAbility * count;
                    }
                }
            }
        }

        private void RegisterSilo()
        {
            SiloComponent[] pool = factory.factorySystem.siloPool;
            for (int i = 1; i < factory.factorySystem.siloCursor; i++)
            {
                ref var ptr = ref pool[i];
                if (ptr.id == i && ptr.bulletId > 0)
                {
                    int count = _positive(20 - ptr.bulletCount);
                    sumSpray += count;
                    served[ptr.bulletId] += count;
                }
            }
        }

        private void ConsumeSilo()
        {
            SiloComponent[] pool = factory.factorySystem.siloPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.siloCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.siloCursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i && ptr.bulletId > 0)
                {
                    int itemId = ptr.bulletId;
                    _serve(itemId, produced, ref ptr.bulletCount, 20, ref count);
                    if (spray)
                    {
                        inc -= count * activeAbility;
                        ptr.bulletInc += activeAbility * count;
                    }
                }
            }
        }

        private void RegisterStorage()
        {
            StorageComponent[] storagePool = factory.factoryStorage.storagePool;
            for (int i = 1; i < factory.factoryStorage.storageCursor; i++)
            {
                if (storagePool[i] != null && storagePool[i].id == i)
                {
                    if (storagePool[i].grids == null)
                    {
                        continue;
                    }
                    for(int j = 0; j < storagePool[i].grids.Length; j++)
                    {
                        if (storagePool[i].grids[j].itemId > 0)
                        {
                            produced[storagePool[i].grids[j].itemId] += storagePool[i].grids[j].count;
                        }
                    }
                }
            }
            TankComponent[] tankPool = factory.factoryStorage.tankPool;
            for (int i = 1; i < factory.factoryStorage.tankCursor; i++)
            {
                if (tankPool[i].id == i)
                {
                    if (tankPool[i].fluidId > 0)
                    {
                        produced[tankPool[i].fluidId] += tankPool[i].fluidCount;
                    }
                }
            }
        }

        private void ConsumeStorage()
        {
            StorageComponent[] storagePool = factory.factoryStorage.storagePool;
            int count = 0;
            for (int k = 1; k < factory.factoryStorage.storageCursor; k++)
            {
                int i = (int)((r + k) % (factory.factoryStorage.storageCursor - 1)) + 1;
                if (storagePool[i] != null && storagePool[i].id == i)
                {
                    if (storagePool[i].grids == null)
                    {
                        continue;
                    }
                    bool change = false;
                    for (int j = 0; j < storagePool[i].grids.Length; j++)
                    {
                        if (storagePool[i].grids[j].itemId > 0)
                        {
                            int itemId = storagePool[i].grids[j].itemId;
                            _produce(itemId, served, ref storagePool[i].grids[j].count, ref count);
                            int incAdd = _split_inc(storagePool[i].grids[j].inc, count);
                            inc += incAdd;
                            storagePool[i].grids[j].inc -= incAdd;
                            if (storagePool[i].grids[j].count <= 0)
                            {
                                storagePool[i].grids[j].itemId = 0;
                                storagePool[i].grids[j].count = 0;
                                storagePool[i].grids[j].inc = 0;
                            }
                            if (count > 0)
                            {
                                change = true;
                            }
                        }
                    }
                    if (change)
                    {
                        storagePool[i].Sort();
                    }
                }
            }
            TankComponent[] tankPool = factory.factoryStorage.tankPool;
            for (int k = 1; k < factory.factoryStorage.tankCursor; k++)
            {
                int i = (int)((r + k) % (factory.factoryStorage.tankCursor - 1)) + 1;
                if (tankPool[i].id == i)
                {
                    if (tankPool[i].fluidId > 0)
                    {
                        int itemId = tankPool[i].fluidId;
                        if (buffer[itemId] > 0)
                        {
                            if (tankPool[i].fluidCount < tankPool[i].fluidCapacity)
                            {
                                count = Math.Min(buffer[itemId], tankPool[i].fluidCapacity - tankPool[i].fluidCount);
                                buffer[itemId] -= count;
                                tankPool[i].fluidCount += count;
                            } else if (tankPool[i].nextTankId > 0)
                            {
                                tankPool[tankPool[i].nextTankId].fluidId = itemId;
                            }
                        }
                        _produce(itemId, served, ref tankPool[i].fluidCount, ref count);
                        int incAdd = _split_inc(tankPool[i].fluidInc, count);
                        inc += incAdd;
                        tankPool[i].fluidInc -= incAdd;
                        if (tankPool[i].fluidCount <= 0)
                        {
                            tankPool[i].fluidId = 0;
                            tankPool[i].fluidCount = 0;
                            tankPool[i].fluidInc = 0;
                        }
                    }
                }
            }
        }

        private void RegisterTrash()
        {
            Cosmic.mutex.WaitOne();
            for (int i = 0; i < MAX_ITEM_COUNT; i++)
            {
                    produced[i] += cosmic.trashProduced[i];
            }
            Cosmic.mutex.ReleaseMutex();
        }

        private void ConsumeTrash()
        {
            int count = 0;
            Cosmic.mutex.WaitOne();
            for (int i = 0; i < MAX_ITEM_COUNT; i++)
            {
                if (served[i] > 0)
                {
                    count = _positive(Math.Min(cosmic.trashProduced[i] - cosmic.trashServed[i], served[i]));
                    served[i] -= count;
                    cosmic.trashServed[i] += count;
                }
            }
            Cosmic.mutex.ReleaseMutex();
        }

        private void ConsumeBuffer()
        {
            for (int i = 0; i < MAX_ITEM_COUNT; i++)
            {
                if (served[i] > 0 && buffer[i] > 0)
                {
                    int count = Math.Min(buffer[i], served[i]);
                    served[i] -= count;
                    buffer[i] -= count;
                }
            }
        }

        private void RegisterFractionator()
        {
            FractionatorComponent[] pool = factory.factorySystem.fractionatorPool;
            for(int i = 1; i < factory.factorySystem.fractionatorCursor; i++)
            {
                if (pool[i].id == i)
                {
                    if (pool[i].fluidId > 0)
                    {
                        int count = _positive(pool[i].fluidInputMax * 4 - pool[i].fluidInputCount);
                        served[pool[i].fluidId] += count;
                        sumSpray += count;
                        count = _positive(pool[i].fluidOutputCount);
                        produced[pool[i].fluidId] += count;
                    }
                    if (pool[i].productId > 0)
                    {
                        produced[pool[i].productId] += _positive(pool[i].productOutputCount - 1);
                    }
                }
            }
        }

        private void ConsumeFractionator()
        {
            FractionatorComponent[] pool = factory.factorySystem.fractionatorPool;
            int count = 0;
            for (int k = 1; k < factory.factorySystem.fractionatorCursor; k++)
            {
                int i = (int)((r + k) % (factory.factorySystem.fractionatorCursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i)
                {
                    if (ptr.fluidId > 0)
                    {
                        int itemId = ptr.fluidId;
                        _serve(itemId, produced, ref ptr.fluidInputCount, 4 * ptr.fluidInputMax, ref count);
                        ptr.fluidInputCargoCount += .25f * count;
                        if (spray)
                        {
                            inc -= count * activeAbility;
                            ptr.fluidInputInc += count * activeAbility;
                        }
                        if (buffer[itemId] < BUFFER_SIZE && ptr.fluidOutputCount > ptr.fluidOutputMax / 2)
                        {
                            buffer[itemId] += ptr.fluidOutputCount;
                            ptr.fluidOutputCount = 0;
                        } else
                        {
                            _produce(itemId, served, ref ptr.fluidOutputCount, ref count);
                        }
                        int incAdd = _split_inc(ptr.fluidOutputInc, count);
                        inc += incAdd;
                        ptr.fluidOutputInc -= incAdd;
                    }
                    if (ptr.productId > 1)
                    {
                        int itemId = ptr.productId;
                        ptr.productOutputCount -= 1;
                        _produce(itemId, served, ref ptr.productOutputCount, ref count);
                        ptr.productOutputCount += 1;
                    }
                }
            }
        }

        private void RegisterTurret()
        {
            TurretComponent[] pool = factory.defenseSystem.turrets.buffer;
            int count = 0;
            for (int k = 1; k < factory.defenseSystem.turrets.cursor; k++)
            {
                ref var ptr = ref pool[k];
                if (ptr.id == k)
                {
                    if (ptr.itemId > 0)
                    {
                        int itemId = ptr.itemId;
                        count = _positive(5 - ptr.itemCount);
                        served[itemId] += count;
                        sumSpray += count;
                    }
                }
            }
        }

        private void ConsumeTurret()
        {
            TurretComponent[] pool = factory.defenseSystem.turrets.buffer;
            int count = 0;
            for (int k = 1; k < factory.defenseSystem.turrets.cursor; k++)
            {
                int i = (int)((r + k) % (factory.defenseSystem.turrets.cursor - 1)) + 1;
                ref var ptr = ref pool[i];
                if (ptr.id == i)
                {
                    if (ptr.itemId > 0)
                    {
                        int itemId = ptr.itemId;
                        int itemCount = ptr.itemCount;
                        _serve(itemId, produced, ref itemCount, 5, ref count);
                        ptr.itemCount = (short)itemCount;
                        if (spray)
                        {
                            inc -= count * activeAbility;
                            ptr.itemInc += (short)(count * activeAbility);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 虚拟喷涂补点：有 MK3 库存时只使用 MK3（原版行为）；
        /// 仅当开关开启且无 MK3 库存时，按 MK2、MK1 的优先级回退补点。
        /// </summary>
        private void Spray()
        {
            if (produced[PROLIFERATOR_MK3] > 0)
            {
                SprayTier(PROLIFERATOR_MK3, INC_SPRAY_TIMES_MK3, EXTRA_INC_SPRAY_TIMES_MK3, INC_ABILITY_MK3, ref consumedProliferatorMk3);
            }
            else if (PlanetWormhole.EnableLowerTierProliferator() && produced[PROLIFERATOR_MK2] > 0)
            {
                SprayTier(PROLIFERATOR_MK2, INC_SPRAY_TIMES_MK2, EXTRA_INC_SPRAY_TIMES_MK2, INC_ABILITY_MK2, ref consumedProliferatorMk2);
            }
            else if (PlanetWormhole.EnableLowerTierProliferator() && produced[PROLIFERATOR_MK1] > 0)
            {
                SprayTier(PROLIFERATOR_MK1, INC_SPRAY_TIMES_MK1, EXTRA_INC_SPRAY_TIMES_MK1, INC_ABILITY_MK1, ref consumedProliferatorMk1);
            }
            if (inc < 1)
            {
                spray = false;
            }
        }

        /// <summary>
        /// 按指定档位参数执行原版补点公式：当全局点数不足以覆盖本周期需求时，
        /// 消耗库存增产剂补点，同步更新当前生效能力值，并登记总消耗与分档消耗。
        /// </summary>
        private void SprayTier(int itemId, int sprayTimes, int extraSprayTimes, int ability, ref int tierConsumed)
        {
            if (inc < sumSpray * ability)
            {
                activeAbility = ability;
                int count = Math.Min(
                    (sumSpray * ability - inc - 1) / (sprayTimes + extraSprayTimes - 1) / ability + 1
                    , produced[itemId]);
                inc += count * (sprayTimes + extraSprayTimes - 1) * ability;
                produced[itemId] -= count;
                served[itemId] += count;
                consumedProliferator += count;
                tierConsumed += count;
            }
        }
    }
}
